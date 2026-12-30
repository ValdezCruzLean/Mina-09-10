using System;
using UnityEngine;
using UnityEngine.Rendering;

// Muestra en la mano derecha el objeto seleccionado del inventario y anima su uso.
// InventarioJugador lo agrega solo si falta. El modelo se copia del objeto recogido.
public class ManoObjetos : MonoBehaviour
{
    [Serializable]
    public class Agarre
    {
        [Tooltip("Largo del lado mayor del objeto en la mano")]
        public float tamano = 0.4f;
        [Range(0f, 1f), Tooltip("Altura del objeto por donde se agarra: 0 = base, 1 = punta")]
        public float altura = 0.4f;
        public Vector3 desplazamiento;
        public Vector3 rotacion;

        public Agarre(float tamano, float altura, Vector3 desplazamiento)
        {
            this.tamano = tamano;
            this.altura = altura;
            this.desplazamiento = desplazamiento;
        }
    }

    // Posición y rotación de la mano, respecto de la cámara, en un momento de la animación
    private struct Clave
    {
        public float tiempo;
        public Vector3 posicion;
        public Quaternion rotacion;

        public Clave(float tiempo, Vector3 posicion, Vector3 rotacion)
        {
            this.tiempo = tiempo;
            this.posicion = posicion;
            this.rotacion = Quaternion.Euler(rotacion);
        }
    }

    [Header("Posición de la mano respecto de la cámara")]
    public Vector3 posicion = new Vector3(0.46f, -0.3f, 0.62f);
    public Vector3 rotacion = new Vector3(-14f, -14f, 6f);
    [Tooltip("Cuánto baja la mano para guardarse")]
    public float bajada = 0.8f;
    [Tooltip("Segundos que tarda en sacar o guardar un objeto")]
    public float duracionCambio = 0.25f;

    [Header("Balanceo al caminar")]
    public float balanceo = 0.012f;
    public float velocidadBalanceo = 9f;

    [Header("Cómo se agarra cada objeto")]
    public Agarre espinas = new Agarre(0.62f, 0.3f, new Vector3(-0.03f, 0.02f, 0.02f));
    public Agarre aguaBendita = new Agarre(0.36f, 0.4f, new Vector3(-0.03f, 0f, 0.02f));
    public Agarre ruda = new Agarre(0.5f, 0.2f, new Vector3(-0.06f, 0f, 0.03f));

    [Header("Partículas al usarlos")]
    public Color colorAgua = new Color(0.45f, 0.75f, 1f);
    public Color colorRuda = new Color(0.35f, 0.8f, 0.25f);

    private InventarioJugador inventario;
    private Camera camara;
    private Transform jugador;
    private Transform mano;
    private int capa;

    private GameObject objetoMostrado; // El del inventario
    private Transform modelo;          // Su copia en la mano
    private float visible = 0f;

    private Clave[] animacion; // null = no se está usando nada
    private TipoObjeto tipoEnUso;
    private float tiempoUso;
    private float momentoEfecto;
    private bool efectoHecho;

    private ParticleSystem particulas;
    private Material materialParticulas;
    private Texture2D texturaParticulas;

    private Vector3 posicionAnterior;
    private float fasePaso;
    private float intensidadPaso;

    void Start()
    {
        inventario = GetComponent<InventarioJugador>();
        FirstPersonController controlador = GetComponentInParent<FirstPersonController>();

        if (inventario == null || controlador == null || controlador.playerCamera == null)
        {
            Debug.LogError("ManoObjetos tiene que estar junto a InventarioJugador, dentro del jugador.");
            enabled = false;
            return;
        }

        camara = controlador.playerCamera;
        jugador = controlador.transform;
        posicionAnterior = jugador.position;
        capa = BuscarCapa();

        mano = new GameObject("ManoDerecha (runtime)").transform;
        mano.SetParent(camara.transform, false);

        CrearBrazo();
        CrearParticulas();

        mano.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (mano != null) Destroy(mano.gameObject);
        if (particulas != null) Destroy(particulas.gameObject);
        Destroy(materialParticulas);
        Destroy(texturaParticulas);
    }

    // Lo llaman ColocarEspinas, UsarAguaBendita y UsarRuda, antes de consumir el objeto
    public void AnimarUso(TipoObjeto tipo)
    {
        if (mano == null || (animacion != null && tipoEnUso == tipo)) return;

        // Si todavía lo estaba sacando, aparece directamente
        if (!MuestraLoSeleccionado()) CrearModelo(inventario.ObjetoSeleccionado());
        if (modelo == null) return;

        visible = 1f;
        mano.gameObject.SetActive(true);

        tipoEnUso = tipo;
        tiempoUso = 0f;
        efectoHecho = false;

        if (tipo == TipoObjeto.Espinas)
        {
            // Se estira hacia el suelo, las suelta y vuelve vacía
            momentoEfecto = 0.22f;
            animacion = new[]
            {
                new Clave(0f, posicion, rotacion),
                new Clave(0.22f, new Vector3(0.3f, -0.58f, 0.95f), new Vector3(2f, -10f, 20f)),
                new Clave(0.32f, new Vector3(0.3f, -0.58f, 0.95f), new Vector3(2f, -10f, 20f)),
                new Clave(0.6f, posicion + Vector3.down * bajada, rotacion)
            };
        }
        else if (tipo == TipoObjeto.AguaBendita)
        {
            // Lleva la botella hacia atrás y salpica hacia adelante
            momentoEfecto = 0.22f;
            animacion = new[]
            {
                new Clave(0f, posicion, rotacion),
                new Clave(0.12f, new Vector3(0.44f, -0.08f, 0.55f), new Vector3(-35f, -14f, -15f)),
                new Clave(0.26f, new Vector3(0.26f, -0.12f, 0.9f), new Vector3(-14f, -14f, 85f)),
                new Clave(0.5f, new Vector3(0.28f, -0.14f, 0.88f), new Vector3(-12f, -14f, 95f)),
                new Clave(0.8f, posicion, rotacion)
            };
        }
        else
        {
            // La levanta y la sacude de lado a lado
            momentoEfecto = 0.18f;
            Vector3 izquierda = new Vector3(0.32f, -0.14f, 0.7f);
            Vector3 derecha = new Vector3(0.42f, -0.14f, 0.7f);
            Vector3 giroIzquierda = new Vector3(-28f, -16f, 32f);
            Vector3 giroDerecha = new Vector3(-28f, -16f, -18f);
            animacion = new[]
            {
                new Clave(0f, posicion, rotacion),
                new Clave(0.18f, izquierda, giroIzquierda),
                new Clave(0.32f, derecha, giroDerecha),
                new Clave(0.46f, izquierda, giroIzquierda),
                new Clave(0.6f, derecha, giroDerecha),
                new Clave(0.9f, posicion, rotacion)
            };
        }
    }

    // Después de que se movieron el jugador y la cámara
    void LateUpdate()
    {
        CalcularBalanceo();

        if (animacion != null)
        {
            AvanzarUso();
            return;
        }

        bool correcto = MuestraLoSeleccionado();
        float destino = correcto && modelo != null ? 1f : 0f;
        visible = Mathf.MoveTowards(visible, destino, Time.deltaTime / Mathf.Max(0.01f, duracionCambio));

        // Con la mano abajo, cambia el modelo sin que se vea
        if (!correcto && visible <= 0f)
        {
            CrearModelo(inventario.ObjetoSeleccionado());
        }

        mano.gameObject.SetActive(visible > 0f);

        float altura = Mathf.SmoothStep(-bajada, 0f, visible);
        mano.localPosition = posicion + Vector3.up * altura + Balanceo();
        mano.localRotation = Quaternion.Euler(rotacion);
    }

    void AvanzarUso()
    {
        tiempoUso += Time.deltaTime;

        int i = 1;
        while (i < animacion.Length - 1 && tiempoUso > animacion[i].tiempo) i++;

        Clave desde = animacion[i - 1];
        Clave hasta = animacion[i];
        float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(desde.tiempo, hasta.tiempo, tiempoUso));

        mano.localPosition = Vector3.Lerp(desde.posicion, hasta.posicion, t) + Balanceo();
        mano.localRotation = Quaternion.Slerp(desde.rotacion, hasta.rotacion, t);

        if (!efectoHecho && tiempoUso >= momentoEfecto)
        {
            efectoHecho = true;
            HacerEfecto();
        }

        if (tiempoUso >= animacion[animacion.Length - 1].tiempo)
        {
            animacion = null;

            // Las espinas terminan con la mano vacía y abajo
            if (modelo == null) visible = 0f;
        }
    }

    void HacerEfecto()
    {
        if (tipoEnUso == TipoObjeto.Espinas)
        {
            QuitarModelo();
        }
        else if (tipoEnUso == TipoObjeto.AguaBendita)
        {
            Emitir(colorAgua, camara.transform.forward, 5f, 14f, 1.2f, 45);
        }
        else
        {
            Emitir(colorRuda, camara.transform.forward, 1.6f, 40f, 0.3f, 35);
        }
    }

    // ---------- Modelo en la mano ----------

    bool MuestraLoSeleccionado()
    {
        GameObject seleccionado = inventario.ObjetoSeleccionado();
        if (seleccionado == null) return modelo == null;
        return modelo != null && objetoMostrado == seleccionado;
    }

    void QuitarModelo()
    {
        if (modelo != null) Destroy(modelo.gameObject);
        modelo = null;
        objetoMostrado = null;
    }

    void CrearModelo(GameObject objeto)
    {
        QuitarModelo();
        if (objeto == null) return;

        objetoMostrado = objeto;
        modelo = new GameObject("Objeto en mano").transform;
        modelo.gameObject.layer = capa;

        // Copia solo lo que se ve, sin colliders, scripts ni brillo
        Matrix4x4 aRaiz = objeto.transform.worldToLocalMatrix;
        Bounds limites = new Bounds();
        bool primero = true;

        foreach (MeshRenderer original in objeto.GetComponentsInChildren<MeshRenderer>(true))
        {
            MeshFilter filtro = original.GetComponent<MeshFilter>();
            if (!original.enabled || filtro == null || filtro.sharedMesh == null) continue;
            if (original.name == BrilloObjeto.NombreCapa || !ActivoDentroDe(original.transform, objeto.transform)) continue;

            Matrix4x4 matriz = aRaiz * original.transform.localToWorldMatrix;
            Transform copia = CrearMalla(original.name, filtro.sharedMesh, original.sharedMaterials);
            copia.SetParent(modelo, false);
            copia.localPosition = matriz.GetPosition();
            copia.localRotation = matriz.rotation;
            copia.localScale = matriz.lossyScale;

            Bounds malla = filtro.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 signo = new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) * 0.5f - 1);
                Vector3 punto = matriz.MultiplyPoint3x4(malla.center + Vector3.Scale(malla.extents, signo));

                if (primero) limites = new Bounds(punto, Vector3.zero);
                else limites.Encapsulate(punto);
                primero = false;
            }
        }

        // Se lleva al tamaño de la mano y se ubica por donde se agarra
        Agarre agarre = AgarreDe(objeto.GetComponent<ObjetoInventario>().tipo);
        float mayor = Mathf.Max(limites.size.x, limites.size.y, limites.size.z);
        float escala = agarre.tamano / Mathf.Max(0.0001f, mayor);
        Vector3 punto0 = limites.center;
        punto0.y = Mathf.Lerp(limites.min.y, limites.max.y, agarre.altura);

        Quaternion giro = Quaternion.Euler(agarre.rotacion);
        modelo.SetParent(mano, false);
        modelo.localScale = Vector3.one * escala;
        modelo.localRotation = giro;
        modelo.localPosition = agarre.desplazamiento - giro * (punto0 * escala);
    }

    bool ActivoDentroDe(Transform hijo, Transform raiz)
    {
        // La raíz está apagada mientras el objeto está en el inventario
        for (Transform t = hijo; t != null && t != raiz; t = t.parent)
        {
            if (!t.gameObject.activeSelf) return false;
        }
        return true;
    }

    Agarre AgarreDe(TipoObjeto tipo)
    {
        if (tipo == TipoObjeto.Espinas) return espinas;
        if (tipo == TipoObjeto.AguaBendita) return aguaBendita;
        return ruda;
    }

    Transform CrearMalla(string nombre, Mesh malla, Material[] materiales)
    {
        GameObject objeto = new GameObject(nombre);
        objeto.layer = capa;
        objeto.AddComponent<MeshFilter>().sharedMesh = malla;

        MeshRenderer render = objeto.AddComponent<MeshRenderer>();
        render.sharedMaterials = materiales;
        render.shadowCastingMode = ShadowCastingMode.Off;
        return objeto.transform;
    }

    // ---------- Balanceo ----------

    void CalcularBalanceo()
    {
        Vector3 movimiento = jugador.position - posicionAnterior;
        posicionAnterior = jugador.position;
        movimiento.y = 0f;

        float velocidad = Time.deltaTime > 0f ? movimiento.magnitude / Time.deltaTime : 0f;
        intensidadPaso = Mathf.MoveTowards(intensidadPaso, velocidad > 0.3f ? 1f : 0f, Time.deltaTime * 4f);
        fasePaso += Time.deltaTime * velocidadBalanceo;
    }

    Vector3 Balanceo()
    {
        Vector3 paso = new Vector3(Mathf.Sin(fasePaso * 0.5f), Mathf.Sin(fasePaso), 0f) * (balanceo * intensidadPaso);
        Vector3 respiracion = Vector3.up * (Mathf.Sin(Time.time * 1.6f) * balanceo * 0.4f);
        return paso + respiracion;
    }

    // ---------- Construcción ----------

    // El brazo del farol se dibuja con una cámara aparte, encima del escenario.
    // Se usa la misma para que la mano no atraviese las paredes.
    int BuscarCapa()
    {
        int capaBrazo = LayerMask.NameToLayer("Brazo");

        foreach (Camera otra in camara.GetComponentsInChildren<Camera>())
        {
            if (capaBrazo >= 0 && (otra.cullingMask & (1 << capaBrazo)) != 0) return capaBrazo;
        }
        return 0;
    }

    void CrearBrazo()
    {
        GameObject original = Resources.Load<GameObject>("BrazoDerecho");
        MeshFilter filtro = original != null ? original.GetComponentInChildren<MeshFilter>() : null;

        // Misma piel que el brazo que sostiene el farol
        Material[] piel = null;
        int capaBrazo = LayerMask.NameToLayer("Brazo");
        foreach (SkinnedMeshRenderer brazo in jugador.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (brazo.gameObject.layer == capaBrazo) piel = brazo.sharedMaterials;
        }

        if (filtro == null || piel == null)
        {
            Debug.LogWarning("ManoObjetos: no se encontró el brazo, se muestra solo el objeto.");
            return;
        }

        CrearMalla("Brazo", filtro.sharedMesh, piel).SetParent(mano, false);
    }

    void CrearParticulas()
    {
        materialParticulas = EfectosHechizo.CrearMaterialParticula(out texturaParticulas);
        if (materialParticulas == null) return;

        GameObject objeto = new GameObject("ParticulasUso (runtime)");
        objeto.SetActive(false);
        objeto.layer = capa;

        particulas = objeto.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = particulas.main;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emision = particulas.emission;
        emision.rateOverTime = 0f;

        ParticleSystem.SizeOverLifetimeModule tamano = particulas.sizeOverLifetime;
        tamano.enabled = true;
        tamano.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        ParticleSystemRenderer render = objeto.GetComponent<ParticleSystemRenderer>();
        render.sharedMaterial = materialParticulas;
        render.shadowCastingMode = ShadowCastingMode.Off;

        objeto.SetActive(true);
    }

    void Emitir(Color color, Vector3 direccion, float velocidad, float apertura, float gravedad, int cantidad)
    {
        if (particulas == null) return;

        // Sale de la parte de arriba del objeto (la boca de la botella, las hojas)
        particulas.transform.position = mano.position + mano.up * 0.2f;
        particulas.transform.rotation = Quaternion.LookRotation(direccion);

        ParticleSystem.MainModule main = particulas.main;
        main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.4f));
        main.startSpeed = new ParticleSystem.MinMaxCurve(velocidad * 0.5f, velocidad);
        main.gravityModifier = gravedad;

        ParticleSystem.ShapeModule forma = particulas.shape;
        forma.shapeType = ParticleSystemShapeType.Cone;
        forma.angle = apertura;
        forma.radius = 0.05f;

        particulas.Emit(cantidad);
    }
}

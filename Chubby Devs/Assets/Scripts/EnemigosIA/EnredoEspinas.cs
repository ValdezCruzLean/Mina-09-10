using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Final de la bruja: salta hacia las espinas, se le enreda el cabello y forcejea.
// El forcejeo se anima por código sobre la pose de rodillas de la animación de caída.
// EnemigoAparece agrega este componente solo si falta.
public class EnredoEspinas : MonoBehaviour
{
    [Header("Salto")]
    public float duracionSalto = 0.65f;
    public float alturaSalto = 1f;
    [Tooltip("A qué distancia del centro de las espinas cae (relativo a la escala de la bruja)")]
    public float separacionCaida = 0.75f;

    [Header("Forcejeo")]
    [Tooltip("Momento de la animación de caída en que está de rodillas (0 a 1)")]
    [Range(0f, 1f)]
    public float momentoDeRodillas = 0.5f;
    [Tooltip("Duración mínima y máxima de cada tirón")]
    public Vector2 duracionTiron = new Vector2(0.9f, 1.6f);
    [Tooltip("Cuánto se sacude, 1 = normal")]
    [Range(0f, 1.5f)]
    public float intensidad = 1f;

    [Header("Cabello")]
    public int cantidadMechones = 28;
    public float grosorMechon = 0.016f;

    private const int PuntosPorMechon = 10;

    private class Mechon
    {
        public LineRenderer linea;
        public Vector2 raiz;         // Posición en la cabeza (costado, altura)
        public Vector3 anclaLocal;   // Punto de las espinas donde quedó enganchado
        public Vector3 curva;        // Desvío propio, para que no sean todos iguales
    }

    private struct PoseHueso
    {
        public Transform hueso;
        public Vector3 posicion;
        public Quaternion rotacion;
    }

    private readonly List<PoseHueso> poseBase = new List<PoseHueso>();
    private readonly List<Mechon> mechones = new List<Mechon>();
    private readonly Vector3[] puntos = new Vector3[PuntosPorMechon];

    private Transform[] columna;
    private Transform cabeza;
    private Transform brazoIzq, antebrazoIzq, manoIzq;
    private Transform brazoDer, antebrazoDer, manoDer;

    private Transform espinas;
    private Quaternion rotacionEspinas;
    private GameObject contenedor;
    private bool forcejeando = false;

    private float tiempo;
    private float tiempoTiron;
    private float duracionActual;
    private float fuerzaActual;
    private float ladoAnterior;
    private float ladoActual;

    // ---------- Salto ----------

    // Punto donde cae: apenas antes del centro, así la cabeza queda sobre las espinas
    public Vector3 PuntoCaida(TrampaEspinas trampa)
    {
        Vector3 centro = Limites(trampa.transform).center;
        Vector3 direccion = centro - transform.position;
        direccion.y = 0f;
        direccion = direccion.sqrMagnitude > 0.001f ? direccion.normalized : transform.forward;

        Vector3 punto = centro - direccion * separacionCaida * transform.lossyScale.y;
        punto.y = transform.position.y;
        return punto;
    }

    public IEnumerator Saltar(Vector3 destino, TrampaEspinas trampa)
    {
        Vector3 origen = transform.position;
        Quaternion giroInicial = transform.rotation;

        Vector3 direccion = Limites(trampa.transform).center - destino;
        direccion.y = 0f;
        Quaternion giroFinal = Quaternion.LookRotation(direccion);

        for (float t = 0f; t < 1f; t += Time.deltaTime / duracionSalto)
        {
            Vector3 posicion = Vector3.Lerp(origen, destino, t);
            posicion.y += 4f * alturaSalto * t * (1f - t);

            transform.SetPositionAndRotation(posicion, Quaternion.Slerp(giroInicial, giroFinal, t * 2f));
            yield return null;
        }

        transform.SetPositionAndRotation(destino, giroFinal);
    }

    // ---------- Enredo ----------

    public void Enredar(TrampaEspinas trampa, Animator animator, string animacionCaida)
    {
        espinas = trampa.transform;
        rotacionEspinas = espinas.rotation;

        // Congela la pose de rodillas; desde acá la mueve LateUpdate
        animator.Play(animacionCaida, 0, momentoDeRodillas);
        animator.Update(0f);
        animator.enabled = false;

        if (!BuscarHuesos(animator.transform))
        {
            Debug.LogWarning("EnredoEspinas: faltan huesos, la bruja queda quieta de rodillas.");
            return;
        }

        poseBase.Clear();
        foreach (Transform hueso in animator.GetComponentsInChildren<Transform>())
        {
            if (hueso == animator.transform) continue;
            poseBase.Add(new PoseHueso { hueso = hueso, posicion = hueso.localPosition, rotacion = hueso.localRotation });
        }

        CrearMechones();

        tiempo = 0f;
        ladoActual = 0f;
        NuevoTiron();
        forcejeando = true;
    }

    public void Soltar()
    {
        forcejeando = false;

        if (espinas != null) espinas.rotation = rotacionEspinas;
        if (contenedor != null) Destroy(contenedor);
        mechones.Clear();
    }

    void OnDestroy()
    {
        if (contenedor != null) Destroy(contenedor);
    }

    void NuevoTiron()
    {
        tiempoTiron = 0f;
        duracionActual = Random.Range(duracionTiron.x, duracionTiron.y);
        fuerzaActual = Random.Range(0.6f, 1f);
        ladoAnterior = ladoActual;
        ladoActual = Random.Range(-1f, 1f);
    }

    void LateUpdate()
    {
        if (!forcejeando) return;

        tiempo += Time.deltaTime;
        tiempoTiron += Time.deltaTime;
        if (tiempoTiron >= duracionActual) NuevoTiron();

        // Entra de a poco para que no se note el cambio desde la animación
        float entrada = Mathf.SmoothStep(0f, 1f, tiempo / 0.4f);

        // Cada tirón: jala rápido, aguanta temblando y el pelo la trae de vuelta
        float fase = tiempoTiron / duracionActual;
        float tiron = fase < 0.6f
            ? Mathf.SmoothStep(0f, 1f, fase / 0.25f)
            : Mathf.SmoothStep(1f, 0f, (fase - 0.6f) / 0.4f);
        float temblor = (Mathf.PerlinNoise(tiempo * 14f, 0f) - 0.5f) * 0.4f * tiron;
        tiron = Mathf.Clamp01(tiron * fuerzaActual + temblor);

        float lado = Mathf.SmoothStep(ladoAnterior, ladoActual, fase / 0.3f);

        AplicarPose(tiron, lado, entrada);

        if (espinas != null)
        {
            espinas.rotation = Quaternion.Euler(temblor * 10f * intensidad, 0f, lado * tiron * 2f * intensidad) * rotacionEspinas;
        }

        ActualizarMechones(tiron, entrada);
    }

    void AplicarPose(float tiron, float lado, float entrada)
    {
        // Siempre parte de la misma pose, si no las rotaciones se acumularían
        foreach (PoseHueso pose in poseBase)
        {
            pose.hueso.localPosition = pose.posicion;
            pose.hueso.localRotation = pose.rotacion;
        }

        float fuerza = entrada * intensidad;
        Vector3 derecha = transform.right;
        Vector3 frente = transform.forward;

        foreach (Transform vertebra in columna)
        {
            Rotar(vertebra, derecha, (4f - 14f * tiron) * fuerza);
            Rotar(vertebra, Vector3.up, lado * 7f * fuerza);
            Rotar(vertebra, frente, lado * 5f * fuerza);
        }

        // El cuerpo tira hacia atrás pero la cabeza queda agarrada
        Rotar(cabeza, derecha, (28f + 22f * tiron) * fuerza);
        Rotar(cabeza, frente, lado * 14f * fuerza);

        // Las manos se agarran el pelo
        float escala = transform.lossyScale.y;
        Vector3 agarre = cabeza.position + (frente * 0.17f + Vector3.up * (0.02f + 0.05f * tiron)) * escala;
        LlevarMano(brazoIzq, antebrazoIzq, manoIzq, agarre - derecha * 0.13f * escala, entrada);
        LlevarMano(brazoDer, antebrazoDer, manoDer, agarre + derecha * 0.13f * escala, entrada);
    }

    static void Rotar(Transform hueso, Vector3 eje, float grados)
    {
        hueso.rotation = Quaternion.AngleAxis(grados, eje) * hueso.rotation;
    }

    static void LlevarMano(Transform brazo, Transform antebrazo, Transform mano, Vector3 objetivo, float peso)
    {
        objetivo = Vector3.Lerp(mano.position, objetivo, peso);

        for (int i = 0; i < 6; i++)
        {
            antebrazo.rotation = Quaternion.FromToRotation(mano.position - antebrazo.position, objetivo - antebrazo.position) * antebrazo.rotation;
            brazo.rotation = Quaternion.FromToRotation(mano.position - brazo.position, objetivo - brazo.position) * brazo.rotation;
        }
    }

    // ---------- Mechones ----------

    void CrearMechones()
    {
        contenedor = new GameObject("CabelloEnredado (runtime)");
        Material material = Resources.Load<Material>("CabelloBruja");
        List<Vector3> anclas = PuntosDeEspinas();

        for (int i = 0; i < cantidadMechones; i++)
        {
            LineRenderer linea = new GameObject("Mechon").AddComponent<LineRenderer>();
            linea.transform.SetParent(contenedor.transform);
            linea.sharedMaterial = material;
            linea.useWorldSpace = true;
            linea.positionCount = PuntosPorMechon;
            linea.generateLightingData = true;
            linea.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.4f);
            linea.widthMultiplier = 0f;

            mechones.Add(new Mechon
            {
                linea = linea,
                raiz = new Vector2(Random.Range(-1f, 1f), Random.value),
                anclaLocal = espinas.InverseTransformPoint(anclas[Random.Range(0, anclas.Count)]),
                curva = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f))
            });
        }
    }

    // Puntos reales del modelo cerca de la cabeza, para que el pelo no quede en el aire
    List<Vector3> PuntosDeEspinas()
    {
        List<Vector3> resultado = new List<Vector3>();
        float alcance = 0.9f * transform.lossyScale.y;

        foreach (MeshFilter filtro in espinas.GetComponentsInChildren<MeshFilter>())
        {
            Mesh malla = filtro.sharedMesh;
            if (malla == null || !malla.isReadable) continue;

            foreach (Vector3 vertice in malla.vertices)
            {
                Vector3 punto = filtro.transform.TransformPoint(vertice);
                if (punto.y < cabeza.position.y && Vector3.Distance(punto, cabeza.position) < alcance)
                {
                    resultado.Add(punto);
                }
            }
        }

        // Respaldo si la malla no se puede leer o no hay nada cerca
        if (resultado.Count == 0)
        {
            Bounds limites = Limites(espinas);
            for (int i = 0; i < 20; i++)
            {
                resultado.Add(limites.center + Vector3.Scale(limites.extents * 0.5f, Random.insideUnitSphere));
            }
        }

        return resultado;
    }

    void ActualizarMechones(float tiron, float entrada)
    {
        if (espinas == null) return;

        float escala = transform.lossyScale.y;

        // Ejes propios del hueso Bip001 Head: -X es arriba, +Y es adelante
        Vector3 arriba = -cabeza.right;
        Vector3 frente = cabeza.up;
        Vector3 costado = -cabeza.forward;

        foreach (Mechon mechon in mechones)
        {
            Vector3 raiz = cabeza.position + (arriba * (0.14f + 0.06f * mechon.raiz.y)
                + costado * 0.075f * mechon.raiz.x - frente * 0.02f) * escala;
            Vector3 ancla = espinas.TransformPoint(mechon.anclaLocal);

            for (int i = 0; i < PuntosPorMechon; i++)
            {
                float t = i / (PuntosPorMechon - 1f);
                float centro = 4f * t * (1f - t);

                // Flojo cuelga y se curva; con el tirón queda tenso
                Vector3 punto = Vector3.Lerp(raiz, ancla, t);
                punto += mechon.curva * 0.08f * centro * (1f - 0.5f * tiron) * escala;
                punto += Vector3.down * 0.18f * centro * (1f - tiron) * escala;
                puntos[i] = punto;
            }

            mechon.linea.SetPositions(puntos);
            mechon.linea.widthMultiplier = grosorMechon * entrada;
        }
    }

    // ---------- Auxiliares ----------

    static Bounds Limites(Transform objeto)
    {
        Renderer[] renderers = objeto.GetComponentsInChildren<Renderer>();
        Bounds limites = new Bounds(objeto.position, Vector3.zero);
        bool primero = true;

        foreach (Renderer r in renderers)
        {
            // El objeto raíz tiene un MeshRenderer sin malla: no cuenta
            if (r.bounds.size == Vector3.zero) continue;

            if (primero) limites = r.bounds;
            else limites.Encapsulate(r.bounds);
            primero = false;
        }

        return limites;
    }

    bool BuscarHuesos(Transform raiz)
    {
        Dictionary<string, Transform> huesos = new Dictionary<string, Transform>();
        foreach (Transform hijo in raiz.GetComponentsInChildren<Transform>())
        {
            huesos[hijo.name] = hijo;
        }

        Transform Hueso(string nombre)
        {
            huesos.TryGetValue("Bip001 " + nombre, out Transform hueso);
            return hueso;
        }

        columna = new[] { Hueso("Spine"), Hueso("Spine1"), Hueso("Spine2") };
        cabeza = Hueso("Head");
        brazoIzq = Hueso("L UpperArm");
        antebrazoIzq = Hueso("L Forearm");
        manoIzq = Hueso("L Hand");
        brazoDer = Hueso("R UpperArm");
        antebrazoDer = Hueso("R Forearm");
        manoDer = Hueso("R Hand");

        return columna[0] != null && columna[1] != null && columna[2] != null && cabeza != null &&
            brazoIzq != null && antebrazoIzq != null && manoIzq != null &&
            brazoDer != null && antebrazoDer != null && manoDer != null;
    }
}

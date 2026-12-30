using System;
using System.Collections;
using UnityEngine;

// Efectos visuales de los hechizos de la bruja: carga en las manos,
// proyectil hacia el jugador e impacto. EnemigoAparece lo agrega solo si falta.
public class EfectosHechizo : MonoBehaviour
{
    [Header("Color de cada hechizo")]
    public Color colorLampara = new Color(1f, 0.45f, 0.1f);
    public Color colorCeguera = new Color(0.6f, 0.15f, 1f);
    public Color colorConfusion = new Color(0.3f, 1f, 0.25f);

    [Header("Proyectil")]
    public float duracionViaje = 0.4f;
    [Tooltip("Distancia al jugador a la que explota, para que se vea en primera persona")]
    public float distanciaImpacto = 0.8f;

    [Header("Luz")]
    public float intensidadLuz = 3f;
    public float alcanceLuz = 5f;

    [Header("Huesos de las manos")]
    public string huesoManoIzquierda = "Bip001 L Hand";
    public string huesoManoDerecha = "Bip001 R Hand";

    private Transform manoIzquierda;
    private Transform manoDerecha;

    private GameObject contenedor;
    private Material material;
    private Texture2D textura;
    private ParticleSystem cargaIzquierda;
    private ParticleSystem cargaDerecha;
    private ParticleSystem proyectil;
    private ParticleSystem impacto;
    private Light luz;
    private bool cargando = false;

    void Awake()
    {
        manoIzquierda = BuscarHueso(huesoManoIzquierda);
        manoDerecha = BuscarHueso(huesoManoDerecha);

        CrearMaterial();

        // Va suelto en la escena para no heredar la escala del modelo
        contenedor = new GameObject("EfectosHechizo (runtime)");

        cargaIzquierda = CrearCarga("Carga izquierda");
        cargaDerecha = CrearCarga("Carga derecha");

        proyectil = CrearSistema("Proyectil", 0.5f, 0.3f, 0.12f, 0.3f, 0.12f, 120f);
        impacto = CrearSistema("Impacto", 0.7f, 2.5f, 0.05f, 0.18f, 0.1f, 0f);

        luz = new GameObject("Luz").AddComponent<Light>();
        luz.transform.SetParent(contenedor.transform);
        luz.type = LightType.Point;
        luz.range = alcanceLuz;
        luz.intensity = intensidadLuz;
        luz.enabled = false;
    }

    void OnDestroy()
    {
        Destroy(contenedor);
        Destroy(material);
        Destroy(textura);
    }

    // Después del Animator, para que las partículas sigan a las manos sin retraso
    void LateUpdate()
    {
        if (!cargando) return;

        cargaIzquierda.transform.position = PosicionMano(manoIzquierda);
        cargaDerecha.transform.position = PosicionMano(manoDerecha);
        luz.transform.position = CentroManos();
    }

    public void IniciarCarga(Color color)
    {
        PonerColor(cargaIzquierda, color);
        PonerColor(cargaDerecha, color);

        cargando = true;
        LateUpdate();

        cargaIzquierda.Play();
        cargaDerecha.Play();

        luz.color = color;
        luz.enabled = true;
    }

    public void DetenerCarga()
    {
        cargando = false;
        cargaIzquierda.Stop();
        cargaDerecha.Stop();
        luz.enabled = false;
    }

    // Lanza el proyectil y avisa con alLlegar cuando impacta
    public void Disparar(Color color, Transform objetivo, Action alLlegar)
    {
        DetenerCarga();
        StartCoroutine(Viajar(color, objetivo, alLlegar));
    }

    IEnumerator Viajar(Color color, Transform objetivo, Action alLlegar)
    {
        Vector3 origen = CentroManos();

        PonerColor(proyectil, color);
        PonerColor(impacto, color);
        proyectil.transform.position = origen;
        proyectil.Play();

        luz.color = color;
        luz.enabled = true;

        for (float t = 0f; t < duracionViaje; t += Time.deltaTime)
        {
            // Se recalcula en cada frame para seguir al jugador si se mueve
            Vector3 posicion = Vector3.Lerp(origen, PuntoImpacto(origen, objetivo), t / duracionViaje);
            proyectil.transform.position = posicion;
            luz.transform.position = posicion;
            yield return null;
        }

        Vector3 final = PuntoImpacto(origen, objetivo);
        proyectil.transform.position = final;
        proyectil.Stop();

        impacto.transform.position = final;
        impacto.Emit(45);

        alLlegar?.Invoke();

        luz.transform.position = final;
        yield return new WaitForSeconds(0.15f);

        if (!cargando) luz.enabled = false;
    }

    Vector3 PuntoImpacto(Vector3 origen, Transform objetivo)
    {
        Vector3 pecho = objetivo.position + Vector3.up * 0.4f;
        return Vector3.MoveTowards(pecho, origen, distanciaImpacto);
    }

    // ---------- Construcción ----------

    Transform BuscarHueso(string nombre)
    {
        foreach (Transform hijo in GetComponentsInChildren<Transform>(true))
        {
            if (hijo.name == nombre) return hijo;
        }

        Debug.LogWarning("EfectosHechizo: no se encontró el hueso " + nombre);
        return null;
    }

    Vector3 PosicionMano(Transform mano)
    {
        return mano != null ? mano.position : transform.position + Vector3.up * 1.2f;
    }

    Vector3 CentroManos()
    {
        return (PosicionMano(manoIzquierda) + PosicionMano(manoDerecha)) * 0.5f;
    }

    void CrearMaterial()
    {
        material = CrearMaterialParticula(out textura);
    }

    // También lo usa ManoObjetos
    public static Material CrearMaterialParticula(out Texture2D textura)
    {
        textura = null;

        // En Resources para que el shader también se incluya en la build
        Material original = Resources.Load<Material>("ParticulaHechizo");
        if (original == null)
        {
            Debug.LogError("Falta el material Resources/ParticulaHechizo.");
            return null;
        }

        // Círculo difuminado, así las partículas no se ven cuadradas
        const int lado = 64;
        textura = new Texture2D(lado, lado, TextureFormat.RGBA32, false);
        textura.wrapMode = TextureWrapMode.Clamp;
        Vector2 centro = Vector2.one * (lado - 1) * 0.5f;

        for (int y = 0; y < lado; y++)
        {
            for (int x = 0; x < lado; x++)
            {
                float alfa = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, y), centro) / (lado * 0.5f));
                textura.SetPixel(x, y, new Color(1f, 1f, 1f, alfa * alfa));
            }
        }
        textura.Apply();

        Material material = new Material(original);
        material.SetTexture("_BaseMap", textura);
        return material;
    }

    ParticleSystem CrearCarga(string nombre)
    {
        // Velocidad negativa: las partículas se concentran hacia la mano
        ParticleSystem ps = CrearSistema(nombre, 0.45f, -0.7f, 0.05f, 0.14f, 0.35f, 60f);
        ParticleSystem.MainModule main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        return ps;
    }

    ParticleSystem CrearSistema(string nombre, float vida, float velocidad, float tamMin, float tamMax, float radio, float emision)
    {
        GameObject objeto = new GameObject(nombre);
        objeto.SetActive(false); // Se configura apagado para que no arranque solo
        objeto.transform.SetParent(contenedor.transform);

        ParticleSystem ps = objeto.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = vida;
        main.startSpeed = velocidad;
        main.startSize = new ParticleSystem.MinMaxCurve(tamMin, tamMax);
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = emision;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radio;

        ParticleSystem.SizeOverLifetimeModule tamano = ps.sizeOverLifetime;
        tamano.enabled = true;
        tamano.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        ParticleSystemRenderer render = objeto.GetComponent<ParticleSystemRenderer>();
        render.sharedMaterial = material;
        render.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        objeto.SetActive(true);
        return ps;
    }

    void PonerColor(ParticleSystem ps, Color color)
    {
        ParticleSystem.MainModule main = ps.main;
        main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.4f));
    }
}

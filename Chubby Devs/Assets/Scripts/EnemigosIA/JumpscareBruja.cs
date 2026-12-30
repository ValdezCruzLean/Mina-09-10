using System.Collections;
using UnityEngine;

// Jumpscare en primer plano: la bruja sale de la oscuridad, se queda gritando
// contra la cámara y termina con un mordisco que deja la pantalla en negro.
// Usa el mismo modelo que persigue al jugador porque tiene la mandíbula articulada.
// EnemigoAparece agrega este componente solo si falta.
public class JumpscareBruja : MonoBehaviour
{
    [Header("Tiempos (segundos)")]
    public float duracionEmbestida = 0.18f;
    public float duracionGrito = 1.15f;
    public float duracionMordisco = 0.12f;

    [Header("Distancia de la cara a la cámara")]
    public float distanciaInicial = 1.7f;
    public float distanciaGrito = 0.26f;
    public float distanciaMordisco = 0.13f;

    [Header("Movimiento")]
    [Tooltip("Cuánto se sacude la cabeza, 1 = normal")]
    [Range(0f, 2f)]
    public float sacudida = 1f;
    [Tooltip("Grados que abre la boca al gritar")]
    public float aperturaBoca = 36f;

    [Header("Luz")]
    public Color colorLuz = new Color(1f, 0.82f, 0.7f);
    public float intensidadLuz = 0.3f;
    public Color colorContraluz = new Color(1f, 0.15f, 0.05f);
    public float intensidadContraluz = 0.3f;

    [Header("Huesos")]
    public string huesoCabeza = "Bip001 Head";
    public string huesoMandibula = "Bip001 Xtra01";

    private Transform cabeza;
    private Transform mandibula;
    private Quaternion cabezaBase;
    private Quaternion mandibulaBase;
    private Transform camara;

    private bool activo = false;
    private float distancia;
    private float apertura;
    private float temblor;

    // Devuelve false si no puede hacerse, para usar el jumpscare original
    public bool Iniciar(Camera camaraSusto, Animator animator, string animacionBrazosArriba, int capa)
    {
        if (camaraSusto == null || animator == null) return false;

        foreach (Transform hijo in GetComponentsInChildren<Transform>(true))
        {
            if (hijo.name == huesoCabeza) cabeza = hijo;
            else if (hijo.name == huesoMandibula) mandibula = hijo;
        }

        if (cabeza == null || mandibula == null)
        {
            Debug.LogWarning("JumpscareBruja: faltan los huesos de la cabeza o la mandíbula.");
            return false;
        }

        camara = camaraSusto.transform;
        camaraSusto.nearClipPlane = 0.02f; // Si no, la cara tan cerca se recorta

        // La cámara del susto solo ve su propia capa
        foreach (Transform hijo in GetComponentsInChildren<Transform>(true))
        {
            hijo.gameObject.layer = capa;
        }

        foreach (SkinnedMeshRenderer malla in GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            malla.enabled = true;
            malla.updateWhenOffscreen = true;
        }

        // Congela la pose con los brazos abiertos; la cara la mueve LateUpdate
        animator.enabled = true;
        animator.Play(animacionBrazosArriba, 0, 0.5f);
        animator.Update(0f);
        animator.enabled = false;

        cabezaBase = cabeza.localRotation;
        mandibulaBase = mandibula.localRotation;

        CrearLuz("Luz", new Vector3(0.15f, -0.28f, 0.03f), colorLuz, intensidadLuz);
        CrearLuz("Contraluz", new Vector3(-0.45f, 0.32f, 0.5f), colorContraluz, intensidadContraluz);

        activo = true;
        StartCoroutine(Secuencia());
        return true;
    }

    IEnumerator Secuencia()
    {
        // 1. Embestida: acelera hacia la cámara abriendo la boca
        for (float t = 0f; t < 1f; t += Time.deltaTime / duracionEmbestida)
        {
            distancia = Mathf.Lerp(distanciaInicial, distanciaGrito, t * t);
            apertura = Mathf.Lerp(0f, aperturaBoca, t);
            temblor = 0.3f;
            yield return null;
        }

        // 2. Grito: se sacude muy fuerte al principio y se va acercando
        for (float t = 0f; t < 1f; t += Time.deltaTime / duracionGrito)
        {
            distancia = Mathf.Lerp(distanciaGrito, distanciaGrito * 0.85f, t);
            apertura = aperturaBoca + Mathf.Sin(Time.time * 45f) * 6f;
            temblor = Mathf.Lerp(1.2f, 0.7f, t);
            yield return null;
        }

        // 3. Mordisco: abre todo y se traga la cámara
        for (float t = 0f; t < 1f; t += Time.deltaTime / duracionMordisco)
        {
            distancia = Mathf.Lerp(distanciaGrito * 0.85f, distanciaMordisco, t);
            apertura = Mathf.Lerp(aperturaBoca, aperturaBoca + 16f, t);
            temblor = 0.3f;
            yield return null;
        }

        // Corte a negro hasta la transición
        activo = false;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            r.enabled = false;
        }
    }

    void LateUpdate()
    {
        if (!activo) return;

        float fuerza = temblor * sacudida;
        float escala = transform.lossyScale.y;

        // De frente a la cámara
        transform.rotation = Quaternion.LookRotation(-camara.forward, camara.up);

        cabeza.localRotation = cabezaBase;
        mandibula.localRotation = mandibulaBase;
        Vector3 ejeBoca = cabeza.InverseTransformDirection(transform.right); // Acompaña a la cabeza al girar
        Rotar(cabeza, transform.forward, Ruido(0f) * 16f * fuerza);
        Rotar(cabeza, transform.up, Ruido(10f) * 12f * fuerza);
        Rotar(cabeza, transform.right, Ruido(20f) * 8f * fuerza);
        Rotar(mandibula, cabeza.TransformDirection(ejeBoca), apertura);

        // Mueve el cuerpo entero para dejar la cara en el punto justo
        Vector3 cara = cabeza.position + camara.up * 0.025f * escala;
        Vector3 objetivo = camara.position + camara.forward * distancia * escala
            + (camara.right * Ruido(30f) + camara.up * Ruido(40f)) * 0.03f * fuerza * escala;
        transform.position += objetivo - cara;
    }

    // Entre -1 y 1, rápido pero sin saltos
    static float Ruido(float semilla)
    {
        return Mathf.Clamp(Mathf.PerlinNoise(Time.time * 20f, semilla) * 2f - 1f, -1f, 1f);
    }

    static void Rotar(Transform hueso, Vector3 eje, float grados)
    {
        hueso.rotation = Quaternion.AngleAxis(grados, eje) * hueso.rotation;
    }

    void CrearLuz(string nombre, Vector3 posicion, Color color, float intensidad)
    {
        Light luz = new GameObject(nombre).AddComponent<Light>();
        luz.transform.SetParent(camara, false);
        luz.transform.localPosition = posicion;
        luz.type = LightType.Point;
        luz.color = color;
        luz.intensity = intensidad;
        luz.range = 4f;
    }
}

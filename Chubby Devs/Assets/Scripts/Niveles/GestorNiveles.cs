using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Cambia de escenario manteniendo un solo nivel en memoria, como Half-Life.
// El jugador, el HUD y los managers pasan a una escena aparte ("Persistente") que nunca
// se descarga durante el viaje, así conservan notas, fósforos, inventario y mapa.
// Se crea solo: no hace falta ponerlo en ninguna escena.
public class GestorNiveles : MonoBehaviour
{
    private const string NOMBRE_PERSISTENTE = "Persistente";
    private const float DURACION_FUNDIDO = 0.3f;
    private const float DURACION_MINIMA = 0.6f;

    private static GestorNiveles instancia;

    public static bool Viajando { get; private set; }

    // Para los enemigos de los escenarios nuevos: el jugador llega desde otra escena,
    // así que no se puede arrastrar en el Inspector. Usar esto en Start().
    public static Transform Jugador
    {
        get
        {
            FirstPersonController control = FindFirstObjectByType<FirstPersonController>();
            return control != null ? control.transform : null;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reiniciar()
    {
        instancia = null;
        Viajando = false;
    }

    // origen: si no es null, se conserva la posición del jugador respecto de ese Transform
    public static void Viajar(string escena, string punto, Transform origen = null)
    {
        if (Viajando || !SePuedeCargar(escena))
        {
            return;
        }

        Viajando = true;
        Obtener().StartCoroutine(instancia.RutinaViaje(escena, punto, origen));
    }

    // Lo usa PuntoEntrada al darle Play a un escenario que no tiene jugador
    public static void ProbarEscenario(string escenaDelJugador, string escenario, string punto)
    {
        if (Viajando || !SePuedeCargar(escenaDelJugador) || !SePuedeCargar(escenario))
        {
            return;
        }

        Viajando = true;
        Obtener().StartCoroutine(instancia.RutinaPrueba(escenaDelJugador, escenario, punto));
    }

    static bool SePuedeCargar(string escena)
    {
        if (!string.IsNullOrEmpty(escena) && Application.CanStreamedLevelBeLoaded(escena))
        {
            return true;
        }

        Debug.LogError($"GestorNiveles: la escena '{escena}' no existe o no está en Build Settings.");
        return false;
    }

    static GestorNiveles Obtener()
    {
        if (instancia == null)
        {
            instancia = new GameObject("GestorNiveles").AddComponent<GestorNiveles>();
            instancia.CrearPantalla();
        }
        return instancia;
    }

    void OnDestroy()
    {
        // Pasa si se carga el menú o la pantalla de perder en el medio
        if (instancia == this)
        {
            instancia = null;
            Viajando = false;
        }
    }

    // ---------- Viaje ----------

    IEnumerator RutinaPrueba(string escenaDelJugador, string escenario, string punto)
    {
        DontDestroyOnLoad(gameObject);
        pantalla.alpha = 1f;
        yield return SceneManager.LoadSceneAsync(escenaDelJugador);
        yield return null; // Deja correr los Start de esa escena
        yield return RutinaViaje(escenario, punto, null);
    }

    IEnumerator RutinaViaje(string escena, string punto, Transform origen)
    {
        FirstPersonController control = FindFirstObjectByType<FirstPersonController>();

        if (control == null)
        {
            Debug.LogError("GestorNiveles: no se encontró al jugador.");
            pantalla.alpha = 0f;
            Viajando = false;
            yield break;
        }

        Transform jugador = control.transform;
        Rigidbody cuerpo = control.GetComponent<Rigidbody>();

        // Congelar al jugador: al descargar el nivel se queda sin piso
        bool podiaMover = control.playerCanMove;
        bool podiaMirar = control.cameraCanMove;
        bool podiaSaltar = control.enableJump;
        control.playerCanMove = false;
        control.cameraCanMove = false;
        control.enableJump = false;
        cuerpo.linearVelocity = Vector3.zero;
        cuerpo.angularVelocity = Vector3.zero;
        cuerpo.isKinematic = true;

        // Se guarda ahora porque la zona se destruye junto con el nivel
        Vector3 posicionRelativa = Vector3.zero;
        Quaternion giroRelativo = Quaternion.identity;
        if (origen != null)
        {
            Quaternion inversa = Quaternion.Inverse(origen.rotation);
            posicionRelativa = inversa * (jugador.position - origen.position);
            giroRelativo = inversa * jugador.rotation;
        }

        yield return Fundir(1f);
        float inicio = Time.unscaledTime;

        // Primero se descarga y después se carga: nunca hay dos niveles en memoria
        Scene nivelViejo = SceneManager.GetActiveScene();
        Scene persistente = MoverPersistentes(nivelViejo, jugador);
        SceneManager.SetActiveScene(persistente);

        yield return SceneManager.UnloadSceneAsync(nivelViejo);
        yield return Resources.UnloadUnusedAssets();
        yield return SceneManager.LoadSceneAsync(escena, LoadSceneMode.Additive);

        // La escena activa define la niebla, el cielo y la luz ambiental
        Scene nivelNuevo = SceneManager.GetSceneByName(escena);
        SceneManager.SetActiveScene(nivelNuevo);

        UbicarJugador(jugador, cuerpo, nivelNuevo, punto, posicionRelativa, giroRelativo);

        while (Time.unscaledTime - inicio < DURACION_MINIMA)
        {
            yield return null;
        }

        cuerpo.isKinematic = false;
        control.playerCanMove = podiaMover;
        control.cameraCanMove = podiaMirar;
        control.enableJump = podiaSaltar;

        yield return Fundir(0f);
        Viajando = false;
    }

    Scene MoverPersistentes(Scene nivel, Transform jugador)
    {
        Scene persistente = SceneManager.GetSceneByName(NOMBRE_PERSISTENTE);
        if (!persistente.isLoaded)
        {
            persistente = SceneManager.CreateScene(NOMBRE_PERSISTENTE);
        }

        SceneManager.MoveGameObjectToScene(gameObject, persistente);

        // Los objetos guardados en el inventario siguen siendo hijos del nivel
        InventarioJugador inventario = jugador.root.GetComponentInChildren<InventarioJugador>(true);
        if (inventario != null)
        {
            ConservarObjeto(inventario.objetoSlot1, persistente);
            ConservarObjeto(inventario.objetoSlot2, persistente);
            ConservarObjeto(inventario.objetoSlot3, persistente);
        }

        // Solo la primera vez: en los viajes siguientes ya están en Persistente
        if (jugador.gameObject.scene == nivel)
        {
            foreach (GameObject raiz in nivel.GetRootGameObjects())
            {
                if (EsPersistente(raiz))
                {
                    SceneManager.MoveGameObjectToScene(raiz, persistente);
                }
            }
        }

        return persistente;
    }

    static void ConservarObjeto(GameObject objeto, Scene persistente)
    {
        if (objeto != null)
        {
            objeto.transform.SetParent(null, true);
            SceneManager.MoveGameObjectToScene(objeto, persistente);
        }
    }

    static bool EsPersistente(GameObject raiz)
    {
        Canvas canvas = raiz.GetComponent<Canvas>();

        return (canvas != null && canvas.renderMode != RenderMode.WorldSpace) ||
            raiz.GetComponentInChildren<FirstPersonController>(true) != null ||
            raiz.GetComponentInChildren<EventSystem>(true) != null ||
            raiz.GetComponentInChildren<ScriptGameManager>(true) != null ||
            raiz.GetComponentInChildren<NoteInventory>(true) != null ||
            raiz.GetComponentInChildren<OnboardingManager>(true) != null ||
            raiz.GetComponentInChildren<SaveSystemSimple>(true) != null;
    }

    static void UbicarJugador(Transform jugador, Rigidbody cuerpo, Scene nivel, string punto,
        Vector3 posicionRelativa, Quaternion giroRelativo)
    {
        PuntoEntrada destino = null;
        foreach (PuntoEntrada candidato in FindObjectsByType<PuntoEntrada>(FindObjectsSortMode.None))
        {
            if (candidato.gameObject.scene == nivel && (destino == null || candidato.id == punto))
            {
                destino = candidato;
            }
        }

        if (destino == null)
        {
            Debug.LogError($"GestorNiveles: '{nivel.name}' no tiene ningún PuntoEntrada.");
            return;
        }

        if (destino.id != punto)
        {
            Debug.LogWarning($"GestorNiveles: no existe el punto '{punto}' en '{nivel.name}', se usa '{destino.id}'.");
        }

        Vector3 posicion = destino.transform.position + destino.transform.rotation * posicionRelativa;
        float giro = (destino.transform.rotation * giroRelativo).eulerAngles.y;

        jugador.SetPositionAndRotation(posicion, Quaternion.Euler(0f, giro, 0f));
        cuerpo.position = posicion;
        cuerpo.rotation = jugador.rotation;
        Physics.SyncTransforms();
    }

    // ---------- Pantalla de carga ----------

    private CanvasGroup pantalla;

    void CrearPantalla()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;

        CanvasScaler escala = gameObject.AddComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = new Vector2(1920f, 1080f);

        pantalla = gameObject.AddComponent<CanvasGroup>();
        pantalla.alpha = 0f;
        pantalla.blocksRaycasts = false;

        Image fondo = new GameObject("Fondo", typeof(RectTransform)).AddComponent<Image>();
        fondo.color = Color.black;
        Estirar(fondo.rectTransform);

        TextMeshProUGUI texto = new GameObject("Texto", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        texto.text = "CARGANDO...";
        texto.fontSize = 42f;
        texto.characterSpacing = 12f;
        texto.alignment = TextAlignmentOptions.Center;
        Estirar(texto.rectTransform);
    }

    void Estirar(RectTransform rect)
    {
        rect.SetParent(transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    IEnumerator Fundir(float objetivo)
    {
        while (!Mathf.Approximately(pantalla.alpha, objetivo))
        {
            pantalla.alpha = Mathf.MoveTowards(pantalla.alpha, objetivo, Time.unscaledDeltaTime / DURACION_FUNDIDO);
            yield return null;
        }
    }
}

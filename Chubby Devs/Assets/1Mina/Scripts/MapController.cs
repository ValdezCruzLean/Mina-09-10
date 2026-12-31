using UnityEngine;
using UnityEngine.SceneManagement;

// Abre y cierra el mapa. Si el escenario tiene un DatosMapa usa el mapa interactivo
// (MapaInteractivo); si no, muestra el panel simple de siempre.
public class MapController : MonoBehaviour
{
    [Header("Referencias UI")]
    public GameObject mapUI;                // Panel completo del mapa
    public RectTransform playerIconUI;      // Icono del jugador
    public RectTransform mapImageUI;        // Imagen del mapa

    [Header("Referencias del Mundo")]
    public Transform player;                // Transform del jugador

    [Header("Límites del mundo (solo para el mapa simple)")]
    public float worldMinX;
    public float worldMaxX;
    public float worldMinZ;
    public float worldMaxZ;

    private static MapController abierto;
    private static int frameCierre = -1;

    // Incluye el frame en que se cierra, para que esa misma tecla no abra otro menú
    public static bool BloqueaMenus => abierto != null || Time.frameCount == frameCierre;

    private bool isOpen = false;
    private MapaInteractivo interactivo;

    // Estado a restaurar al cerrar
    private FirstPersonController control;
    private bool podiaMirar;
    private bool podiaSaltar;
    private bool podiaHacerZoom;
    private CursorLockMode bloqueoCursor;
    private bool cursorVisible;

    void Start()
    {
        control = GetComponent<FirstPersonController>();
        PrepararInteractivo();
        SceneManager.activeSceneChanged += AlCambiarEscena;
    }

    void OnDestroy()
    {
        SceneManager.activeSceneChanged -= AlCambiarEscena;
    }

    void OnDisable()
    {
        if (isOpen) Cerrar();
    }

    // Al viajar a otro escenario cambia el mapa
    void AlCambiarEscena(Scene anterior, Scene nueva)
    {
        PrepararInteractivo();
    }

    void PrepararInteractivo()
    {
        DatosMapa datos = DatosMapa.ParaEscena(SceneManager.GetActiveScene().name);

        if (interactivo == null)
        {
            if (datos == null) return;

            interactivo = gameObject.AddComponent<MapaInteractivo>();
            interactivo.Construir(mapUI.transform, mapImageUI, player);
            playerIconUI.gameObject.SetActive(false);
            mapUI.GetComponentInParent<Canvas>(true).sortingOrder = 100; // Por encima de la mira
        }

        interactivo.CambiarMapa(datos);
    }

    void Update()
    {
        bool mapInput =
        Input.GetKeyDown(KeyCode.M) ||
        Input.GetKeyDown(KeyCode.JoystickButton6); // SELECT

        bool cerrarInput = mapInput ||
        Input.GetKeyDown(KeyCode.Escape) ||
        Input.GetKeyDown(KeyCode.JoystickButton7); // START

        if (isOpen && cerrarInput)
        {
            Cerrar();
        }
        else if (!isOpen && mapInput && Time.timeScale > 0f && !GestorNiveles.Viajando)
        {
            // Con timeScale en 0 ya hay otro menú abierto (pausa o notas)
            Abrir();
        }

        if (!isOpen) return;

        if (interactivo != null)
            interactivo.Actualizar();
        else
            UpdatePlayerIcon();
    }

    void Abrir()
    {
        isOpen = true;
        abierto = this;
        mapUI.SetActive(true);

        if (interactivo == null) return;

        Time.timeScale = 0f;

        bloqueoCursor = Cursor.lockState;
        cursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // No se apaga el componente entero: si se suelta la tecla de agacharse
        // mientras está apagado, el jugador queda agachado
        if (control != null)
        {
            podiaMirar = control.cameraCanMove;
            podiaSaltar = control.enableJump;
            podiaHacerZoom = control.enableZoom;
            control.cameraCanMove = false;
            control.enableJump = false;
            control.enableZoom = false;
        }

        interactivo.AlAbrir();
    }

    void Cerrar()
    {
        isOpen = false;
        abierto = null;
        frameCierre = Time.frameCount;
        if (mapUI != null) mapUI.SetActive(false);

        if (interactivo == null) return;

        Time.timeScale = 1f;
        Cursor.lockState = bloqueoCursor;
        Cursor.visible = cursorVisible;

        if (control != null)
        {
            control.cameraCanMove = podiaMirar;
            control.enableJump = podiaSaltar;
            control.enableZoom = podiaHacerZoom;
        }
    }

    void UpdatePlayerIcon()
    {
        // Normalizar la posicion del jugador entre 0 y 1
        float normalizedX = Mathf.InverseLerp(worldMinX, worldMaxX, player.position.x);
        float normalizedZ = Mathf.InverseLerp(worldMinZ, worldMaxZ, player.position.z);

        // Obtener el tamaño del mapa UI
        float mapWidth = mapImageUI.rect.width;
        float mapHeight = mapImageUI.rect.height;

        // Convertir a coordenadas UI dentro de la imagen
        float posX = (normalizedX * mapWidth) - (mapWidth / 2f);
        float posY = (normalizedZ * mapHeight) - (mapHeight / 2f);

        playerIconUI.anchoredPosition = new Vector2(posX, posY);

        // Rotar icono segun direccion del jugador
        playerIconUI.localEulerAngles = new Vector3(0, 0, -player.eulerAngles.y);
    }
}

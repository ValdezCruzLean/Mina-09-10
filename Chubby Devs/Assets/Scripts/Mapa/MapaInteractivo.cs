using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Vista con zoom y desplazamiento, inspirada en el mapa de Resident Evil 4 Remake.
// Se dibuja sobre la mitad izquierda del panel existente; la lista "Descubrir lugares"
// con sus tildes queda como estaba. MapController la crea y la maneja.
public class MapaInteractivo : MonoBehaviour
{
    private const float ZOOM_MINIMO = 1f;
    private const float ZOOM_MAXIMO = 4f;
    private const float ZOOM_INICIAL = 2f;
    private const float VELOCIDAD_PANEO = 900f;
    private const float DISTANCIA_DESCUBRIR = 10f;
    private const float RADIO_SELECCION = 26f;

    private static readonly Color colorJugador = new Color(1f, 0.85f, 0.35f);
    private static readonly Color colorNota = new Color(0.95f, 0.95f, 0.9f);
    private static readonly Color colorObjeto = new Color(0.4f, 0.9f, 0.55f);
    private static readonly Color colorRecuerdo = new Color(0.8f, 0.6f, 1f);
    private static readonly Color colorBloqueado = new Color(0.9f, 0.2f, 0.15f);
    private static readonly Color colorAbierto = new Color(0.35f, 0.85f, 1f);
    private static readonly Color colorPin = new Color(1f, 0.45f, 0.1f);

    private static readonly Color areaSinExplorar = new Color(0f, 0f, 0f, 0.55f);
    private static readonly Color areaVisitada = new Color(1f, 0.55f, 0.15f, 0.3f);
    private static readonly Color areaCompleta = new Color(0.2f, 0.6f, 1f, 0.35f);

    private class Marca
    {
        public GameObject objeto;       // null = marca fija (jugador, pin)
        public string nombre;
        public RectTransform rect;
        public Image imagen;
        public bool hayQueDescubrirla;
        public bool descubierta;
        public ZonaTransicion zona;
    }

    private class AreaDibujada
    {
        public DatosMapa.Area datos;
        public Image imagen;
        public GameObject tilde;
        public string estado;
    }

    private DatosMapa datos;
    private Transform jugador;
    private Camera camara;
    private RectTransform tildes;

    private RectTransform visor;
    private RectTransform contenido;
    private Image imagenMapa;
    private TextMeshProUGUI titulo;
    private RectTransform fondoEtiqueta;
    private TextMeshProUGUI etiqueta;
    private TextMeshProUGUI controles;
    private TextMeshProUGUI sinMapa;
    private GameObject mira;

    private readonly List<Marca> marcas = new List<Marca>();
    private readonly List<AreaDibujada> areas = new List<AreaDibujada>();
    private readonly HashSet<string> visitados = new HashSet<string>();
    private Edificio[] edificios = new Edificio[0];
    private Marca marcaJugador;
    private Marca marcaPin;
    private DesbloquearZona barrera;
    private RectTransform lineaBarrera;

    private float zoom = ZOOM_INICIAL;
    private Vector2 mouseAnterior;
    private Vector2 inicioClic;
    private bool arrastrando;
    private float proximaRevision;

    // ---------- Construcción ----------

    public void Construir(Transform panel, RectTransform contenedorTildes, Transform transformJugador)
    {
        jugador = transformJugador;
        tildes = contenedorTildes;
        camara = GetComponentInChildren<Camera>(true);

        // Fondo opaco: tapa el mapa chico dibujado en el panel
        Image fondo = CrearImagen("VisorMapa", panel, null, new Color(0.02f, 0.03f, 0.04f));
        visor = fondo.rectTransform;
        Anclar(visor, new Vector2(0.02f, 0.1f), new Vector2(0.545f, 0.94f));
        visor.gameObject.AddComponent<RectMask2D>();

        imagenMapa = CrearImagen("Contenido", visor, null, Color.white);
        contenido = imagenMapa.rectTransform;

        sinMapa = CrearTexto("SinMapa", visor, 30f, TextAlignmentOptions.Center);
        sinMapa.text = "No tenés un mapa de esta zona";
        Anclar(sinMapa.rectTransform, Vector2.zero, Vector2.one);

        mira = CrearImagen("Mira", visor, IconosMapa.Anillo, Color.white).gameObject;
        ((RectTransform)mira.transform).sizeDelta = new Vector2(30f, 30f);

        fondoEtiqueta = CrearImagen("Etiqueta", visor, null, new Color(0f, 0f, 0f, 0.8f)).rectTransform;
        etiqueta = CrearTexto("Texto", fondoEtiqueta, 24f, TextAlignmentOptions.Center);
        Anclar(etiqueta.rectTransform, Vector2.zero, Vector2.one);

        titulo = CrearTexto("TituloMapa", panel, 30f, TextAlignmentOptions.Left);
        Anclar(titulo.rectTransform, new Vector2(0.02f, 0.945f), new Vector2(0.545f, 0.995f));

        controles = CrearTexto("Controles", panel, 19f, TextAlignmentOptions.Left);
        controles.color = new Color(1f, 1f, 1f, 0.75f);
        Anclar(controles.rectTransform, new Vector2(0.02f, 0.01f), new Vector2(0.545f, 0.045f));

        CrearReferencia(panel, 0, IconosMapa.Flecha, colorJugador, "Vos");
        CrearReferencia(panel, 1, IconosMapa.Cuadrado, colorNota, "Nota");
        CrearReferencia(panel, 2, IconosMapa.Circulo, colorObjeto, "Objeto");
        CrearReferencia(panel, 3, IconosMapa.Circulo, colorRecuerdo, "Recuerdo");
        CrearReferencia(panel, 4, IconosMapa.Rombo, colorBloqueado, "Bloqueado");
        CrearReferencia(panel, 5, IconosMapa.Rombo, colorAbierto, "Paso abierto");
    }

    void CrearReferencia(Transform panel, int indice, Sprite icono, Color color, string nombre)
    {
        float ancho = 0.525f / 6f;
        float x = 0.02f + ancho * indice;

        Image imagen = CrearImagen("Ref " + nombre, panel, icono, color);
        imagen.rectTransform.anchorMin = imagen.rectTransform.anchorMax = new Vector2(x + 0.007f, 0.07f);
        imagen.rectTransform.sizeDelta = new Vector2(20f, 20f);

        TextMeshProUGUI texto = CrearTexto("Ref texto " + nombre, panel, 20f, TextAlignmentOptions.Left);
        texto.text = nombre;
        Anclar(texto.rectTransform, new Vector2(x + 0.016f, 0.05f), new Vector2(x + ancho, 0.09f));
    }

    // null = el escenario no tiene mapa
    public void CambiarMapa(DatosMapa nuevos)
    {
        foreach (Transform hijo in contenido)
        {
            Destroy(hijo.gameObject);
        }
        marcas.Clear();
        areas.Clear();
        marcaPin = null;
        marcaJugador = null;
        barrera = null;
        lineaBarrera = null;
        edificios = new Edificio[0];

        datos = nuevos;
        contenido.gameObject.SetActive(datos != null);
        sinMapa.gameObject.SetActive(datos == null);
        fondoEtiqueta.gameObject.SetActive(false);
        titulo.text = datos != null ? datos.titulo.ToUpper() : "";

        if (datos == null) return;

        imagenMapa.sprite = datos.imagen;
        DibujarAreas();
        BuscarMarcas();
    }

    void DibujarAreas()
    {
        edificios = FindObjectsByType<Edificio>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        if (datos.areas == null) return;

        foreach (DatosMapa.Area area in datos.areas)
        {
            Image imagen = CrearImagen(area.edificio, contenido, null, areaSinExplorar);
            Anclar(imagen.rectTransform, area.rect.min, area.rect.max);

            Transform tilde = string.IsNullOrEmpty(area.tilde) ? null : tildes.Find(area.tilde);
            areas.Add(new AreaDibujada
            {
                datos = area,
                imagen = imagen,
                tilde = tilde != null ? tilde.gameObject : null
            });
        }
    }

    void BuscarMarcas()
    {
        barrera = FindFirstObjectByType<DesbloquearZona>();
        if (barrera != null)
        {
            lineaBarrera = CrearImagen("Barrera", contenido, null, colorBloqueado).rectTransform;
        }

        // Incluye inactivos: la zona del próximo enemigo está apagada hasta que se abre
        foreach (NotePickup nota in FindObjectsByType<NotePickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            CrearMarca(nota.gameObject, "Nota", IconosMapa.Cuadrado, colorNota, 16f, true);
        }

        foreach (ObjetoInventario objeto in FindObjectsByType<ObjetoInventario>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            CrearMarca(objeto.gameObject, NombreObjeto(objeto.tipo), IconosMapa.Circulo, colorObjeto, 18f, true);
        }

        foreach (Collider posible in FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!posible.CompareTag("ObjetosDeAmigos")) continue;
            CrearMarca(posible.gameObject, "Recuerdo de un amigo", IconosMapa.Circulo, colorRecuerdo, 18f, true);
        }

        foreach (ZonaTransicion zona in FindObjectsByType<ZonaTransicion>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Marca marca = CrearMarca(zona.gameObject, zona.nombreVisible, IconosMapa.Rombo, colorBloqueado, 26f, false);
            marca.zona = zona;
        }

        foreach (MarcadorMapa marcador in FindObjectsByType<MarcadorMapa>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            CrearMarca(marcador.gameObject, marcador.nombre, IconosMapa.Rombo, marcador.color, 26f, false);
        }

        // Al final para que queden por encima
        marcaPin = CrearMarca(null, "Tu marca", IconosMapa.Anillo, colorPin, 30f, false);
        marcaPin.rect.gameObject.SetActive(false);
        marcaJugador = CrearMarca(null, "Vos", IconosMapa.Flecha, colorJugador, 34f, false);
    }

    static string NombreObjeto(TipoObjeto tipo)
    {
        return tipo == TipoObjeto.AguaBendita ? "Agua bendita" : tipo.ToString();
    }

    Marca CrearMarca(GameObject objeto, string nombre, Sprite icono, Color color, float tamano, bool hayQueDescubrirla)
    {
        Image imagen = CrearImagen(nombre, contenido, icono, color);
        imagen.rectTransform.sizeDelta = new Vector2(tamano, tamano);

        Marca marca = new Marca
        {
            objeto = objeto,
            nombre = nombre,
            rect = imagen.rectTransform,
            imagen = imagen,
            hayQueDescubrirla = hayQueDescubrirla
        };
        marcas.Add(marca);
        return marca;
    }

    // ---------- Descubrimiento (con el mapa cerrado) ----------

    void Update()
    {
        if (datos == null || Time.time < proximaRevision || camara == null) return;
        proximaRevision = Time.time + 0.25f;

        foreach (Marca marca in marcas)
        {
            if (marca.hayQueDescubrirla && !marca.descubierta && marca.objeto != null && LoEstaViendo(marca.objeto))
            {
                marca.descubierta = true;
            }
        }
    }

    bool LoEstaViendo(GameObject objeto)
    {
        Vector3 posicion = objeto.transform.position;
        Vector3 ojos = camara.transform.position;

        if (!objeto.activeInHierarchy || (posicion - ojos).sqrMagnitude > DISTANCIA_DESCUBRIR * DISTANCIA_DESCUBRIR)
        {
            return false;
        }

        Vector3 enPantalla = camara.WorldToViewportPoint(posicion);
        if (enPantalla.z <= 0f || enPantalla.x < 0f || enPantalla.x > 1f || enPantalla.y < 0f || enPantalla.y > 1f)
        {
            return false;
        }

        // Una pared en el medio lo tapa; el mueble donde está apoyado no
        return !Physics.Linecast(ojos, posicion, out RaycastHit golpe, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
            golpe.transform.IsChildOf(objeto.transform) ||
            golpe.transform.IsChildOf(jugador) ||
            (golpe.point - posicion).sqrMagnitude < 1f;
    }

    // ---------- Uso (con el mapa abierto) ----------

    public void AlAbrir()
    {
        if (datos == null) return;

        arrastrando = false;
        mouseAnterior = Input.mousePosition;
        CentrarEnJugador();
        Actualizar();
    }

    public void Actualizar()
    {
        bool joystick = ScriptGameManager.CurrentDevice == InputDevice.Joystick;

        controles.text = joystick
            ? "Stick: mover   LT/RT: zoom   R3: centrar   A: marcar   Select: cerrar"
            : "Arrastrar o WASD: mover   Rueda: zoom   C: centrar   Clic: marcar   M: cerrar";
        mira.SetActive(joystick && datos != null);

        if (datos == null) return;

        Vector2 cursor = Vector2.zero; // Con joystick se apunta con el centro
        bool cursorAdentro = true;
        if (!joystick)
        {
            cursorAdentro = RectTransformUtility.RectangleContainsScreenPoint(visor, Input.mousePosition, null);
            cursor = CursorEnVisor(Input.mousePosition);
        }

        Mover(joystick, cursor, cursorAdentro);
        ActualizarAreas();
        ActualizarMarcas();
        ActualizarBarrera();
        MostrarEtiqueta(cursor, cursorAdentro);
    }

    Vector2 CursorEnVisor(Vector2 pantalla)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(visor, pantalla, null, out Vector2 local);
        return local - visor.rect.center;
    }

    void Mover(bool joystick, Vector2 cursor, bool cursorAdentro)
    {
        float delta = Time.unscaledDeltaTime;

        // Zoom hacia donde se apunta
        float cambio = joystick
            ? (Input.GetAxisRaw("RightTrigger") - Input.GetAxisRaw("LeftTrigger")) * 1.5f * delta
            : (cursorAdentro ? Input.mouseScrollDelta.y * 0.15f : 0f);
        if (Mathf.Abs(cambio) > 0.0001f)
        {
            Vector2 punto = AUv(cursor);
            zoom = Mathf.Clamp(zoom * (1f + cambio), ZOOM_MINIMO, ZOOM_MAXIMO);
            AplicarZoom();
            contenido.anchoredPosition += cursor - AVisor(punto);
        }

        // Teclado y stick (Raw: el suavizado de GetAxis no avanza con el juego pausado)
        Vector2 direccion = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        contenido.anchoredPosition -= Vector2.ClampMagnitude(direccion, 1f) * VELOCIDAD_PANEO * delta;

        // Arrastre con el mouse; un clic sin mover pone o saca la marca
        Vector2 mouse = Input.mousePosition;
        if (Input.GetMouseButtonDown(0) && cursorAdentro && !joystick)
        {
            arrastrando = true;
            inicioClic = mouse;
        }
        else if (arrastrando && Input.GetMouseButton(0))
        {
            contenido.anchoredPosition += CursorEnVisor(mouse) - CursorEnVisor(mouseAnterior);
        }
        if (arrastrando && Input.GetMouseButtonUp(0))
        {
            arrastrando = false;
            if ((mouse - inicioClic).sqrMagnitude < 36f) AlternarPin(cursor);
        }
        mouseAnterior = mouse;

        if (Input.GetKeyDown(KeyCode.JoystickButton0)) AlternarPin(Vector2.zero);

        if (Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.JoystickButton9))
        {
            CentrarEnJugador();
        }

        LimitarPaneo();
    }

    void CentrarEnJugador()
    {
        AplicarZoom();
        contenido.anchoredPosition -= AVisor(datos.AMapa(jugador.position));
        LimitarPaneo();
    }

    // Se agranda la imagen en vez de escalarla: así los íconos no crecen
    void AplicarZoom()
    {
        float proporcion = datos.imagen != null ? datos.imagen.rect.width / datos.imagen.rect.height : 1f;
        float ancho = Mathf.Max(visor.rect.width, visor.rect.height * proporcion) * zoom;
        contenido.sizeDelta = new Vector2(ancho, ancho / proporcion);
    }

    void LimitarPaneo()
    {
        Vector2 limite = Vector2.Max(Vector2.zero, (contenido.sizeDelta - visor.rect.size) / 2f);
        Vector2 posicion = contenido.anchoredPosition;
        posicion.x = Mathf.Clamp(posicion.x, -limite.x, limite.x);
        posicion.y = Mathf.Clamp(posicion.y, -limite.y, limite.y);
        contenido.anchoredPosition = posicion;
    }

    // De 0-1 sobre la imagen a píxeles desde el centro del visor, y al revés
    Vector2 AVisor(Vector2 uv)
    {
        return contenido.anchoredPosition + Vector2.Scale(uv - Vector2.one * 0.5f, contenido.sizeDelta);
    }

    Vector2 AUv(Vector2 enVisor)
    {
        Vector2 relativo = enVisor - contenido.anchoredPosition;
        return new Vector2(relativo.x / contenido.sizeDelta.x, relativo.y / contenido.sizeDelta.y) + Vector2.one * 0.5f;
    }

    void AlternarPin(Vector2 enVisor)
    {
        GameObject pin = marcaPin.rect.gameObject;

        if (pin.activeSelf && (AVisor(marcaPin.rect.anchorMin) - enVisor).magnitude < RADIO_SELECCION)
        {
            pin.SetActive(false);
            return;
        }

        pin.SetActive(true);
        marcaPin.rect.anchorMin = marcaPin.rect.anchorMax = AUv(enVisor);
    }

    void ActualizarAreas()
    {
        foreach (Edificio edificio in edificios)
        {
            if (edificio != null && edificio.Visitado) visitados.Add(edificio.buildingName);
        }

        foreach (AreaDibujada area in areas)
        {
            if (area.tilde != null && area.tilde.activeSelf)
            {
                area.imagen.color = areaCompleta;
                area.estado = "Completo";
            }
            else if (visitados.Contains(area.datos.edificio))
            {
                area.imagen.color = areaVisitada;
                area.estado = area.tilde != null ? "Queda algo por encontrar" : "Visitado";
            }
            else
            {
                area.imagen.color = areaSinExplorar;
                area.estado = "Sin explorar";
            }
        }
    }

    void ActualizarMarcas()
    {
        foreach (Marca marca in marcas)
        {
            if (marca == marcaPin || marca == marcaJugador) continue;

            // Al recogerlos se desactivan, y dejan de mostrarse
            bool visible = marca.objeto != null && marca.objeto.activeInHierarchy &&
                (marca.descubierta || !marca.hayQueDescubrirla);
            marca.rect.gameObject.SetActive(visible);

            if (!visible) continue;

            marca.rect.anchorMin = marca.rect.anchorMax = datos.AMapa(marca.objeto.transform.position);
            if (marca.zona != null)
            {
                marca.imagen.color = marca.zona.Bloqueada ? colorBloqueado : colorAbierto;
            }
        }

        Vector2 posicion = datos.AMapa(jugador.position);
        marcaJugador.rect.anchorMin = marcaJugador.rect.anchorMax = posicion;
        Vector2 frente = Vector2.Scale(datos.AMapa(jugador.position + jugador.forward) - posicion, contenido.sizeDelta);
        marcaJugador.rect.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(frente.y, frente.x) * Mathf.Rad2Deg - 90f);
    }

    void ActualizarBarrera()
    {
        if (lineaBarrera == null) return;

        bool cerrada = barrera != null && barrera.gameObject.activeInHierarchy;
        lineaBarrera.gameObject.SetActive(cerrada);
        if (!cerrada) return;

        // La pared es un cubo estirado: se dibuja a lo largo de su lado más largo
        Transform pared = barrera.transform;
        Vector3 mitad = pared.lossyScale.x > pared.lossyScale.z
            ? pared.right * pared.lossyScale.x * 0.5f
            : pared.forward * pared.lossyScale.z * 0.5f;
        Vector2 a = datos.AMapa(pared.position - mitad);
        Vector2 b = datos.AMapa(pared.position + mitad);
        Vector2 largo = Vector2.Scale(b - a, contenido.sizeDelta);

        lineaBarrera.anchorMin = lineaBarrera.anchorMax = (a + b) / 2f;
        lineaBarrera.sizeDelta = new Vector2(largo.magnitude, 4f);
        lineaBarrera.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(largo.y, largo.x) * Mathf.Rad2Deg);
    }

    void MostrarEtiqueta(Vector2 cursor, bool cursorAdentro)
    {
        string texto = cursorAdentro ? TextoBajoCursor(cursor) : null;
        fondoEtiqueta.gameObject.SetActive(texto != null);
        if (texto == null) return;

        etiqueta.text = texto;
        fondoEtiqueta.sizeDelta = new Vector2(etiqueta.GetPreferredValues(texto).x + 24f, 38f);

        // Sin salirse del visor
        Vector2 limite = (visor.rect.size - fondoEtiqueta.sizeDelta) / 2f;
        Vector2 posicion = cursor + new Vector2(0f, 42f);
        posicion.x = Mathf.Clamp(posicion.x, -limite.x, limite.x);
        posicion.y = Mathf.Clamp(posicion.y, -limite.y, limite.y);
        fondoEtiqueta.anchoredPosition = posicion;
    }

    string TextoBajoCursor(Vector2 cursor)
    {
        string texto = null;
        float menor = RADIO_SELECCION;

        foreach (Marca marca in marcas)
        {
            if (!marca.rect.gameObject.activeSelf) continue;

            float distancia = (AVisor(marca.rect.anchorMin) - cursor).magnitude;
            if (distancia < menor)
            {
                menor = distancia;
                texto = marca.nombre;
                if (marca.zona != null && marca.zona.Bloqueada) texto += " (bloqueado)";
            }
        }

        if (texto == null)
        {
            Vector2 uv = AUv(cursor);
            foreach (AreaDibujada area in areas)
            {
                if (area.datos.rect.Contains(uv)) texto = $"{area.datos.edificio}: {area.estado}";
            }
        }

        return texto;
    }

    // ---------- Auxiliares de UI ----------

    static Image CrearImagen(string nombre, Transform padre, Sprite sprite, Color color)
    {
        GameObject objeto = new GameObject(nombre, typeof(RectTransform));
        objeto.layer = padre.gameObject.layer;
        objeto.transform.SetParent(padre, false);
        Image imagen = objeto.AddComponent<Image>();
        imagen.sprite = sprite;
        imagen.color = color;
        imagen.raycastTarget = false;
        return imagen;
    }

    static TextMeshProUGUI CrearTexto(string nombre, Transform padre, float tamano, TextAlignmentOptions alineacion)
    {
        GameObject objeto = new GameObject(nombre, typeof(RectTransform));
        objeto.layer = padre.gameObject.layer;
        objeto.transform.SetParent(padre, false);
        TextMeshProUGUI texto = objeto.AddComponent<TextMeshProUGUI>();
        texto.fontSize = tamano;
        texto.alignment = alineacion;
        texto.textWrappingMode = TextWrappingModes.NoWrap;
        texto.raycastTarget = false;
        return texto;
    }

    static void Anclar(RectTransform rect, Vector2 minimo, Vector2 maximo)
    {
        rect.anchorMin = minimo;
        rect.anchorMax = maximo;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}

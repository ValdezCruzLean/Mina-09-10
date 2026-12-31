using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Guarda solo: al conseguir la lámpara y el primer aceite, al terminar el onboarding, con cada
// objeto de la bruja o de los amigos, y al derrotar a la bruja.
// Start corre después que el de los demás para restaurar sobre la escena ya inicializada.
[DefaultExecutionOrder(1000)]
public class PuntosDeGuardado : MonoBehaviour
{
    public static PuntosDeGuardado Instancia { get; private set; }

    [Tooltip("La lámpara y las primeras latas de aceite: al juntar todo se hace el primer guardado")]
    public GameObject[] objetosIniciales;

    [Tooltip("Al cargar, segundos de respiro antes de que la bruja vuelva a actuar")]
    public float respiroBruja = 6f;

    private class Seguido
    {
        public string id;
        public GameObject objeto;
        public bool guardaAlRecoger;
        public bool deInventario;
        public bool recogido;

        // Las latas y la lámpara se destruyen; el resto se desactiva
        public bool Falta => objeto == null || !objeto.activeSelf;
    }

    private readonly List<Seguido> seguidos = new List<Seguido>();
    private readonly Dictionary<string, Edificio> edificios = new Dictionary<string, Edificio>();

    private string escena;
    private bool inicialesListos;
    private bool yuyoSeFue;
    private bool brujaDerrotada;

    private FirstPersonController control;
    private RecoleccionObjeto recoleccion;
    private CanvasFosforos fosforos;
    private Lamp lampara;
    private InventarioJugador inventario;
    private NPCDialogue yuyo;
    private DesaparicionYuyo salidaYuyo;
    private EnemigoAparece bruja;
    private ActivarIA activadorBruja;

    void Awake()
    {
        Instancia = this;
    }

    void Start()
    {
        escena = SceneManager.GetActiveScene().name;

        control = Buscar<FirstPersonController>();
        recoleccion = Buscar<RecoleccionObjeto>();
        inventario = Buscar<InventarioJugador>();
        salidaYuyo = Buscar<DesaparicionYuyo>();
        bruja = Buscar<EnemigoAparece>();
        activadorBruja = Buscar<ActivarIA>();

        if (control == null || recoleccion == null || inventario == null || salidaYuyo == null)
        {
            Debug.LogError("PuntosDeGuardado: falta el jugador, el inventario o Yuyo. No se va a guardar.");
            enabled = false;
            return;
        }

        fosforos = recoleccion.canvasFosforos;
        lampara = recoleccion.manoActivador.GetComponentInChildren<Lamp>(true);
        yuyo = salidaYuyo.npcDialogue;

        RegistrarObjetos();
        CrearAviso();

        DatosPartida datos = Partida.TomarPendiente(escena);
        if (datos != null) Restaurar(datos);

        // Lo que ya está hecho no tiene que volver a guardar
        foreach (Seguido seguido in seguidos) seguido.recogido = seguido.Falta;
        inicialesListos = TieneIniciales();
        yuyoSeFue = salidaYuyo.YaSeFue;
        brujaDerrotada = bruja != null && bruja.Derrotada;
    }

    static T Buscar<T>() where T : Object
    {
        return FindFirstObjectByType<T>(FindObjectsInactive.Include);
    }

    // ---------- Seguimiento ----------

    void RegistrarObjetos()
    {
        HashSet<string> ids = new HashSet<string>();

        foreach (Collider c in FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (c.CompareTag("ObjetosDeAmigos") || c.CompareTag("ObjetosInventario")) Seguir(c.gameObject, true, ids);
            else if (c.CompareTag("LamparaViejo") || c.CompareTag("Fosforo")) Seguir(c.gameObject, false, ids);
        }

        foreach (NotePickup nota in FindObjectsByType<NotePickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Seguir(nota.gameObject, false, ids);
        foreach (NPConboarding aviso in FindObjectsByType<NPConboarding>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Seguir(aviso.gameObject, false, ids);
        if (activadorBruja != null) Seguir(activadorBruja.gameObject, false, ids);

        foreach (Edificio edificio in FindObjectsByType<Edificio>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            edificios[Id(edificio.gameObject)] = edificio;
    }

    void Seguir(GameObject objeto, bool guardaAlRecoger, HashSet<string> ids)
    {
        // Lo que empieza apagado en la escena no cuenta como recogido
        if (!objeto.activeSelf || seguidos.Exists(s => s.objeto == objeto)) return;

        string id = Id(objeto);
        if (!ids.Add(id))
        {
            Debug.LogWarning($"PuntosDeGuardado: hay dos objetos iguales en el mismo lugar ({id}).", objeto);
        }
        seguidos.Add(new Seguido
        {
            id = id,
            objeto = objeto,
            guardaAlRecoger = guardaAlRecoger,
            deInventario = objeto.CompareTag("ObjetosInventario")
        });
    }

    // Nombre y posición inicial: sobrevive a que se reorganice la jerarquía
    static string Id(GameObject objeto)
    {
        Vector3 p = objeto.transform.position;
        return string.Format(CultureInfo.InvariantCulture, "{0}@{1:F1},{2:F1},{3:F1}", objeto.name, p.x, p.y, p.z);
    }

    bool TieneIniciales()
    {
        if (!recoleccion.manoActivadorYaEncendida) return false;

        foreach (GameObject objeto in objetosIniciales)
        {
            if (objeto != null && objeto.activeSelf) return false;
        }
        return true;
    }

    // Después de los Update de este cuadro: el objeto ya se sumó y se apagó
    void LateUpdate()
    {
        // Al viajar a otro escenario los objetos de este se destruyen: no se recogieron
        if (SceneManager.GetActiveScene().name != escena) return;

        bool guardar = false;

        foreach (Seguido seguido in seguidos)
        {
            if (seguido.recogido || !seguido.Falta) continue;
            seguido.recogido = true;
            guardar |= seguido.guardaAlRecoger;
        }

        if (!inicialesListos && TieneIniciales()) inicialesListos = guardar = true;
        if (!yuyoSeFue && salidaYuyo.YaSeFue) yuyoSeFue = guardar = true;
        if (!brujaDerrotada && bruja != null && bruja.Derrotada) brujaDerrotada = guardar = true;

        // Si no se puede ahora, queda incluido en el próximo guardado
        if (guardar && PuedeGuardar()) Guardar();
    }

    // En la pelea final las espinas y la ruda se gastan: guardar sin ellas y con la bruja
    // viva dejaría una partida imposible de terminar
    bool PuedeGuardar()
    {
        if (!control.gameObject.activeInHierarchy || SceneManager.GetActiveScene().name != escena) return false;
        if (bruja == null || bruja.Derrotada) return true;

        foreach (Seguido seguido in seguidos)
        {
            if (seguido.deInventario && seguido.objeto == null) return false;
        }
        return true;
    }

    // ---------- Guardar ----------

    // Botón "Guardar" del menú de pausa
    public void GuardarManual()
    {
        if (PuedeGuardar()) Guardar();
        else Avisar("No podés guardar en plena pelea");
    }

    void Guardar()
    {
        DatosPartida datos = new DatosPartida
        {
            escena = escena,
            posicion = control.transform.position,
            giro = control.transform.eulerAngles.y,

            tieneLampara = recoleccion.manoActivadorYaEncendida,
            aceite = fosforos.cantidadFosforos,
            lamparaEncendida = lampara.lamparaEncendida,
            barraVisible = TimeLight.Instance.barraLampara.gameObject.activeSelf,
            segundosLampara = TimeLight.Instance.seconds,

            habloConYuyo = yuyo.dialogoCompletado,
            yuyoSeFue = salidaYuyo.YaSeFue,
            vioConsejoAceite = recoleccion.ConsejoAceiteMostrado,
            vioConsejoMapa = fosforos.TutorialMapaMostrado,
            vioConsejoNotas = NoteHUD.Instance.TutorialNotasMostrado,

            objetosEncontrados = ScriptGameManager.instance.ObjetosTotalesEncontrados,
            brujaDespierta = activadorBruja != null && !activadorBruja.gameObject.activeSelf,
            brujaDerrotada = bruja != null && bruja.Derrotada
        };

        foreach (Seguido seguido in seguidos)
        {
            if (seguido.Falta) datos.recogidos.Add(seguido.id);
        }

        foreach (GameObject objeto in new[] { inventario.objetoSlot1, inventario.objetoSlot2, inventario.objetoSlot3 })
        {
            Seguido seguido = objeto != null ? seguidos.Find(s => s.objeto == objeto) : null;
            if (seguido != null) datos.inventario.Add(seguido.id);
        }

        foreach (KeyValuePair<string, Edificio> par in edificios)
        {
            if (par.Value != null && par.Value.Visitado) datos.edificiosVisitados.Add(par.Key);
        }

        Avisar(Partida.Guardar(datos) ? "Progreso guardado" : "No se pudo guardar");
    }

    // ---------- Restaurar ----------

    void Restaurar(DatosPartida datos)
    {
        HashSet<string> recogidos = new HashSet<string>(datos.recogidos);
        foreach (Seguido seguido in seguidos)
        {
            if (!recogidos.Contains(seguido.id)) continue;

            NotePickup nota = seguido.objeto.GetComponent<NotePickup>();
            if (nota != null) NoteInventory.Instance.Restaurar(nota.noteData);
            seguido.objeto.SetActive(false);
        }

        foreach (string id in datos.inventario)
        {
            Seguido seguido = seguidos.Find(s => s.id == id);
            if (seguido != null) inventario.AgregarObjeto(seguido.objeto);
            else Debug.LogWarning($"PuntosDeGuardado: '{id}' ya no está en la escena.");
        }

        foreach (string id in datos.edificiosVisitados)
        {
            if (!edificios.TryGetValue(id, out Edificio edificio)) continue;
            edificio.Visitado = true;
            if (edificio.TryGetComponent(out Collider zona)) zona.enabled = false;
        }

        if (datos.objetosEncontrados > 0) ScriptGameManager.instance.SumarObjetos(datos.objetosEncontrados);

        RestaurarYuyoYLampara(datos);
        RestaurarBruja(datos);
        UbicarJugador(datos);
    }

    void RestaurarYuyoYLampara(DatosPartida datos)
    {
        if (datos.habloConYuyo)
        {
            yuyo.RestaurarCompletado();
            recoleccion.enabled = true;
        }
        if (datos.yuyoSeFue) salidaYuyo.RestaurarSalida();

        recoleccion.ConsejoAceiteMostrado = datos.vioConsejoAceite;
        fosforos.TutorialMapaMostrado = datos.vioConsejoMapa;
        NoteHUD.Instance.TutorialNotasMostrado = datos.vioConsejoNotas;

        for (int i = 0; i < datos.aceite; i++) fosforos.SumarFosforo();

        if (!datos.tieneLampara) return;

        recoleccion.manoActivador.SetActive(true);
        recoleccion.manoActivadorYaEncendida = true;
        // Directo a la pose final, sin la animación que traba al jugador
        recoleccion.manoActivador.GetComponent<Animator>().Play("LevantarLampara", 0, 1f);

        TimeLight tiempo = TimeLight.Instance;
        tiempo.MostrarSoloSilueta();
        if (datos.barraVisible) tiempo.MostrarBarraCompleta();
        tiempo.seconds = datos.segundosLampara;
        if (datos.lamparaEncendida)
        {
            lampara.lamparaEncendida = true;
            tiempo.IniciarTiempo();
        }

        if (!datos.vioConsejoMapa && datos.aceite > 0)
        {
            OnboardingManager.Instance.MostrarConsejo("Presiona {LIGHT} para encender la lámpara.");
        }
    }

    void RestaurarBruja(DatosPartida datos)
    {
        if (bruja == null) return;

        if (datos.brujaDerrotada) bruja.RestaurarDerrota();
        else if (datos.brujaDespierta) StartCoroutine(DespertarBruja());
    }

    IEnumerator DespertarBruja()
    {
        yield return new WaitForSeconds(respiroBruja);
        bruja.ActivarIA();
    }

    void UbicarJugador(DatosPartida datos)
    {
        Quaternion giro = Quaternion.Euler(0f, datos.giro, 0f);
        control.transform.SetPositionAndRotation(datos.posicion, giro);

        Rigidbody cuerpo = control.GetComponent<Rigidbody>();
        cuerpo.position = datos.posicion;
        cuerpo.rotation = giro;
        cuerpo.linearVelocity = Vector3.zero;
        Physics.SyncTransforms();
    }

    // ---------- Aviso en pantalla ----------

    private CanvasGroup aviso;
    private TextMeshProUGUI textoAviso;
    private Coroutine rutinaAviso;

    void CrearAviso()
    {
        GameObject raiz = new GameObject("AvisoGuardado (runtime)");
        raiz.transform.SetParent(transform, false);

        Canvas canvas = raiz.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;

        CanvasScaler escala = raiz.AddComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = new Vector2(1920f, 1080f);

        aviso = raiz.AddComponent<CanvasGroup>();
        aviso.alpha = 0f;
        aviso.blocksRaycasts = false;

        textoAviso = new GameObject("Texto", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        textoAviso.fontSize = 30f;
        textoAviso.alignment = TextAlignmentOptions.BottomLeft;
        textoAviso.raycastTarget = false;

        RectTransform rect = textoAviso.rectTransform;
        rect.SetParent(raiz.transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(50f, 40f);
        rect.sizeDelta = new Vector2(700f, 50f);
    }

    void Avisar(string mensaje)
    {
        textoAviso.text = mensaje;
        if (rutinaAviso != null) StopCoroutine(rutinaAviso);
        rutinaAviso = StartCoroutine(MostrarAviso());
    }

    // Tiempo real: también se tiene que ver con el juego en pausa
    IEnumerator MostrarAviso()
    {
        aviso.alpha = 1f;
        yield return new WaitForSecondsRealtime(2f);

        while (aviso.alpha > 0f)
        {
            aviso.alpha -= Time.unscaledDeltaTime * 1.5f;
            yield return null;
        }
    }
}

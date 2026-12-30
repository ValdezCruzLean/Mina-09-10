using UnityEngine;

// Le da peso al brazo del farol: el brazo se atrasa y rebota al girar, caminar
// y caer, y la lámpara cuelga de la manija como un péndulo.
// Va en brazos2 (el objeto que se activa al recoger la lámpara).
public class PesoLampara : MonoBehaviour
{
    // Resorte con amortiguación: llega al objetivo pasándose un poco
    private struct Resorte
    {
        public float valor;
        public float velocidad;

        public void Avanzar(float objetivo, float rigidez, float amortiguacion, float dt)
        {
            velocidad += ((objetivo - valor) * rigidez * rigidez - 2f * amortiguacion * rigidez * velocidad) * dt;
            valor += velocidad * dt;
        }
    }

    [Header("Brazo")]
    [Range(0f, 2f), Tooltip("Cuánto se mueve el brazo en general. 0 = fijo")]
    public float peso = 1f;
    [Tooltip("Más bajo = el brazo tarda más en acompañar, parece más pesado")]
    public float rigidez = 9f;
    [Tooltip("Grados que se atrasa por cada grado por segundo de giro")]
    public float atrasoGiro = 0.02f;
    public float atrasoMaximo = 8f;
    [Tooltip("Golpe hacia abajo en cada paso")]
    public float golpePaso = 0.22f;
    [Tooltip("Grados que baja el brazo al correr")]
    public float caidaCorrer = 2.5f;
    [Tooltip("Cuánto se hunde el brazo al aterrizar")]
    public float golpeCaida = 0.2f;

    [Header("Lámpara colgando")]
    [Tooltip("Largo del péndulo: más largo = se balancea más lento")]
    public float largo = 0.45f;
    [Range(0f, 0.5f), Tooltip("Cuánto la sacuden los arranques, frenadas y giros")]
    public float inercia = 0.18f;
    [Tooltip("Envión lateral que recibe en cada paso")]
    public float envionPaso = 0.3f;
    [Tooltip("Qué tan rápido se queda quieta")]
    public float frenado = 1.1f;
    public float anguloMaximo = 38f;

    [Header("Velocidades de referencia")]
    public float velocidadCaminar = 5f;
    public float velocidadCorrer = 7f;

    private Rigidbody cuerpo;
    private Transform jugador;
    private Transform camara;

    private Vector3 posicionBase;
    private Quaternion rotacionBase;
    private Vector3 hombro; // En el espacio del jugador: el brazo gira desde ahí

    private Transform lampara;
    private Transform manija;
    private Vector3 enganche;        // En el espacio de la lámpara
    private Vector3 engancheManija;  // El mismo punto en el espacio de la manija
    private Quaternion giroRelativo;

    private Resorte cabeceo, guinada, rolido, altura;
    private Vector3 colgante;           // Del enganche al centro de la lámpara, en el mundo
    private Vector3 velocidadColgante;
    private Vector3 velocidadManija;
    private Vector3 desfaseAnterior;
    private float guinadaAnterior, cabeceoAnterior;
    private Vector3 velocidadJugador;
    private float fase;
    private bool primerCuadro;

    void Awake()
    {
        cuerpo = GetComponentInParent<Rigidbody>();
        if (cuerpo == null)
        {
            Debug.LogError("PesoLampara tiene que estar dentro del jugador.");
            enabled = false;
            return;
        }

        jugador = cuerpo.transform;
        FirstPersonController controlador = cuerpo.GetComponent<FirstPersonController>();
        camara = controlador != null && controlador.playerCamera != null ? controlador.playerCamera.transform : jugador;

        posicionBase = transform.localPosition;
        rotacionBase = transform.localRotation;
        hombro = posicionBase;

        foreach (Transform hueso in GetComponentsInChildren<Transform>(true))
        {
            if (hueso.name == "mixamorig:LeftArm") hombro = jugador.InverseTransformPoint(hueso.position);
        }

        PrepararLampara();
    }

    // Toma el punto donde estaba enganchada y reemplaza la física por el péndulo.
    // Como hijo del jugador, el Rigidbody se movía pegado a él y no se notaba el peso.
    void PrepararLampara()
    {
        ConfigurableJoint union = GetComponentInChildren<ConfigurableJoint>(true);
        if (union == null || union.connectedBody == null)
        {
            Debug.LogWarning("PesoLampara: no se encontró la unión de la lámpara, se mueve solo el brazo.");
            return;
        }

        lampara = union.transform;
        manija = union.connectedBody.transform;
        enganche = union.anchor;
        engancheManija = manija.InverseTransformPoint(lampara.TransformPoint(enganche));
        giroRelativo = Quaternion.Inverse(manija.rotation) * lampara.rotation;

        lampara.GetComponent<Rigidbody>().isKinematic = true;
        foreach (Joint resto in lampara.GetComponents<Joint>())
        {
            Destroy(resto);
        }
    }

    void OnEnable()
    {
        cabeceo = guinada = rolido = altura = new Resorte();
        colgante = Vector3.down * largo;
        velocidadColgante = velocidadManija = velocidadJugador = Vector3.zero;
        fase = 0f;
        primerCuadro = true;
    }

    // Después del Animator y de que se movió el jugador
    void LateUpdate()
    {
        // Un tirón de FPS no tiene que revolear la lámpara
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;

        float guinadaActual = jugador.eulerAngles.y;
        float cabeceoActual = camara.localEulerAngles.x;
        if (primerCuadro)
        {
            guinadaAnterior = guinadaActual;
            cabeceoAnterior = cabeceoActual;
        }
        float giroHorizontal = Mathf.DeltaAngle(guinadaAnterior, guinadaActual) / dt;
        float giroVertical = Mathf.DeltaAngle(cabeceoAnterior, cabeceoActual) / dt;
        guinadaAnterior = guinadaActual;
        cabeceoAnterior = cabeceoActual;

        float verticalAnterior = velocidadJugador.y;
        velocidadJugador = Vector3.Lerp(velocidadJugador, cuerpo.linearVelocity, 1f - Mathf.Exp(-12f * dt));

        // Al aterrizar el cuerpo frena de golpe y el brazo sigue bajando
        if (!primerCuadro) altura.velocidad -= (velocidadJugador.y - verticalAnterior) * golpeCaida;

        MoverBrazo(giroHorizontal, giroVertical, dt);

        if (lampara != null)
        {
            MoverLampara(dt);
        }
        primerCuadro = false;
    }

    void MoverBrazo(float giroHorizontal, float giroVertical, float dt)
    {
        Vector3 local = jugador.InverseTransformDirection(velocidadJugador);
        float rapidez = new Vector2(local.x, local.z).magnitude;
        float caminar = Mathf.InverseLerp(0.3f, velocidadCaminar, rapidez);
        float correr = Mathf.InverseLerp(velocidadCaminar, velocidadCorrer, rapidez);

        // La fase avanza 1 por paso
        float faseAnterior = fase;
        if (caminar > 0f) fase += Mathf.Lerp(1.8f, 2.7f, correr) * dt;
        if (Mathf.Floor(fase) != Mathf.Floor(faseAnterior))
        {
            Pisar(caminar * (1f + 0.6f * correr));
        }

        float vaiven = Mathf.Sin(fase * Mathf.PI) * caminar;
        Vector3 tiron = jugador.InverseTransformDirection(colgante) / Mathf.Max(0.01f, largo);

        // La lámpara también tira del brazo cuando se balancea (tiron)
        float objetivoCabeceo = Limitar(-giroVertical * atrasoGiro * 0.5f) + caidaCorrer * correr - tiron.z * 3f;
        float objetivoGuinada = Limitar(-giroHorizontal * atrasoGiro) + vaiven * 0.7f + tiron.x * 3f;
        float objetivoRolido = -vaiven * 1.2f - tiron.x * 4f;
        float objetivoAltura = Mathf.Sin(Time.time * 1.4f) * 0.005f - 0.012f * correr;

        // Pasos cortos para que los resortes no dependan de los FPS
        int pasos = Mathf.CeilToInt(dt / 0.008f);
        float h = dt / pasos;
        for (int i = 0; i < pasos; i++)
        {
            cabeceo.Avanzar(objetivoCabeceo, rigidez, 0.45f, h);
            guinada.Avanzar(objetivoGuinada, rigidez, 0.45f, h);
            rolido.Avanzar(objetivoRolido, rigidez, 0.45f, h);
            altura.Avanzar(objetivoAltura, rigidez * 1.4f, 0.4f, h);
        }

        Quaternion giro = Quaternion.Euler(cabeceo.valor * peso, guinada.valor * peso, rolido.valor * peso);
        Vector3 corrimiento = new Vector3(vaiven * 0.012f, altura.valor, 0f) * peso;

        transform.localPosition = hombro + giro * (posicionBase - hombro) + corrimiento;
        transform.localRotation = giro * rotacionBase;
    }

    float Limitar(float grados)
    {
        return Mathf.Clamp(grados, -atrasoMaximo, atrasoMaximo);
    }

    void Pisar(float fuerza)
    {
        altura.velocidad -= golpePaso * fuerza;

        // Un pie empuja hacia cada lado
        float lado = Mathf.Repeat(Mathf.Floor(fase), 2f) < 1f ? 1f : -1f;
        velocidadColgante += (jugador.right * lado + jugador.forward * Random.Range(-0.35f, 0.35f)) * (envionPaso * fuerza);
    }

    void MoverLampara(float dt)
    {
        Vector3 pivote = manija.TransformPoint(engancheManija);

        // Velocidad de la manija, suavizada: la física avanza a saltos entre cuadros
        Vector3 desfase = pivote - jugador.position;
        if (primerCuadro) desfaseAnterior = desfase;
        Vector3 instantanea = velocidadJugador + (desfase - desfaseAnterior) / dt;
        desfaseAnterior = desfase;

        Vector3 nueva = Vector3.Lerp(velocidadManija, instantanea, 1f - Mathf.Exp(-14f * dt));
        // Lo que la mano acelera, la lámpara lo siente al revés
        Vector3 sacudida = -(nueva - velocidadManija) * inercia;
        velocidadManija = nueva;

        int pasos = Mathf.CeilToInt(dt / 0.008f);
        float h = dt / pasos;
        for (int i = 0; i < pasos; i++)
        {
            velocidadColgante += sacudida / pasos + Physics.gravity * h;
            velocidadColgante *= Mathf.Exp(-frenado * h);

            Vector3 direccion = (colgante + velocidadColgante * h).normalized;

            float angulo = Vector3.Angle(Vector3.down, direccion);
            if (angulo > anguloMaximo)
            {
                direccion = Vector3.RotateTowards(Vector3.down, direccion, anguloMaximo * Mathf.Deg2Rad, 0f);
                velocidadColgante *= 0.6f;
            }

            colgante = direccion * largo;
            velocidadColgante -= direccion * Vector3.Dot(velocidadColgante, direccion);
        }

        // Cuelga hacia abajo aunque la mano esté inclinada, sin salirse de la manija
        Quaternion apoyada = manija.rotation * giroRelativo;
        Vector3 arriba = apoyada * Vector3.up;
        Vector3 destino = Vector3.RotateTowards(arriba, -colgante.normalized, 60f * Mathf.Deg2Rad, 0f);

        lampara.rotation = Quaternion.FromToRotation(arriba, destino) * apoyada;
        lampara.position += pivote - lampara.TransformPoint(enganche);
    }
}

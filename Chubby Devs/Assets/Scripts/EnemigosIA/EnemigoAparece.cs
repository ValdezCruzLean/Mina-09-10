using UnityEngine;
using UnityEngine.AI;
using System.Collections;

public class EnemigoAparece : MonoBehaviour, IJefe
{
    private enum Estado
    {
        Dormida,          // Todavía no se activó la IA
        Oculta,           // Entre una aparición y la siguiente
        Acechando,        // Visible, persigue al jugador y puede atacar
        Lanzando,         // Se detiene un momento para lanzar un hechizo
        Observando,       // Visible, quieta, mirando al jugador
        PersecucionFinal, // El jugador tiene los 3 objetos
        Espantada,        // Huye brevemente por la ruda, después retoma la persecución
        Saltando,         // En el aire hacia las espinas
        Atrapada,         // Enredada en las espinas, espera el agua bendita
        Derrotada,
        Jumpscare         // Atrapó al jugador
    }

    // Avisa cuando la derrotan: DesbloquearZona abre la barrera
    public event System.Action AlSerDerrotada;

    public Transform jugador;
    public float distanciaAparicion = 10f;
    public float tiempoEntreApariciones = 15f;
    public float duracionAparicion = 12f;

    [Header("Comportamiento por Aparición")]
    [Tooltip("0 = siempre persigue, 1 = siempre se queda quieta mirando")]
    [Range(0f, 1f)]
    public float probabilidadObservar = 0.5f;

    [Header("Mecánica de Ataques por Cercanía")]
    public float distanciaEfecto = 3.5f;
    public Lamp lamparaJugador;
    public EfectoVisionJugador efectoVision;
    public EfectoConfusionCamara confusionCamara;

    [Header("Lanzamiento de Hechizos")]
    [Tooltip("Segundos de carga antes de que salga el hechizo")]
    public float tiempoCarga = 0.7f;
    [Tooltip("Segundos que sigue quieta después de lanzarlo")]
    public float tiempoRecuperacion = 0.7f;

    [Header("Persecución Final")]
    public InventarioJugador inventario;
    public float velocidadPersecucionFinal = 6f;
    public float giroPersecucionFinal = 720f;
    public float distanciaTrampa = 1.5f;
    [Tooltip("Desde qué distancia se lanza sobre las espinas si las tiene de frente")]
    public float distanciaSalto = 3.5f;

    [Header("Ruda")]
    [Tooltip("Segundos que la ruda mantiene alejada a la bruja")]
    public float duracionEspanto = 5f;
    [Tooltip("Metros que se aleja del jugador")]
    public float distanciaHuida = 12f;

    [Header("Animaciones de la Bruja")]
    public Animator animatorBruja;
    public string animacionCorrer = "RUN";
    public string animacionQuieta = "IDLE";
    public string animacionHechizo = "HECHIZO";
    public string animacionCaida = "DEATH";

    private Estado estado = Estado.Dormida;
    // Espantada sigue contando como persecución: solo es una pausa
    public bool EnPersecucionFinal => estado == Estado.PersecucionFinal || estado == Estado.Espantada;

    public bool Derrotada => estado == Estado.Derrotada;

    private int ataqueElegido;
    private bool yaAtacoEnEstaAparicion = false;
    private Coroutine cicloApariciones;

    private NavMeshAgent agente;
    private Renderer[] renderers;
    private JumpTrigger miJumpscare;
    private Collider miCollider;
    private AudioSource miAudioSource;
    private EfectosHechizo efectos;
    private EnredoEspinas enredo;

    void Start()
    {
        agente = GetComponent<NavMeshAgent>();
        renderers = GetComponentsInChildren<Renderer>();
        miJumpscare = GetComponent<JumpTrigger>();
        miCollider = GetComponent<Collider>();
        miAudioSource = GetComponent<AudioSource>();

        efectos = GetComponent<EfectosHechizo>();
        if (efectos == null)
        {
            efectos = gameObject.AddComponent<EfectosHechizo>();
        }

        enredo = GetComponent<EnredoEspinas>();
        if (enredo == null)
        {
            enredo = gameObject.AddComponent<EnredoEspinas>();
        }

        // Lo usa JumpTrigger cuando la bruja atrapa al jugador
        if (GetComponent<JumpscareBruja>() == null)
        {
            gameObject.AddComponent<JumpscareBruja>();
        }

        CambiarVisibilidad(false);
    }

    void Update()
    {
        // Solo desde el ciclo normal: nunca dormida, atrapada ni derrotada
        if (EnCicloNormal() && InventarioCompleto())
        {
            IniciarPersecucionFinal();
        }

        switch (estado)
        {
            case Estado.Acechando:
                if (PerseguirJugador())
                {
                    ChequearDistanciaAtaque();
                }
                break;

            case Estado.Observando:
                MirarAlJugador();
                break;

            case Estado.PersecucionFinal:
                if (PerseguirJugador())
                {
                    ComprobarEspinas();
                }
                break;

            case Estado.Espantada:
                ComprobarEspinas();
                break;
        }
    }

    bool EnCicloNormal()
    {
        return estado == Estado.Oculta || estado == Estado.Acechando ||
            estado == Estado.Lanzando || estado == Estado.Observando;
    }

    bool InventarioCompleto()
    {
        return inventario != null &&
            inventario.objetoSlot1 != null &&
            inventario.objetoSlot2 != null &&
            inventario.objetoSlot3 != null;
    }

    // ---------- Ciclo de apariciones ----------

    public void ActivarIA()
    {
        if (estado != Estado.Dormida)
        {
            return;
        }

        estado = Estado.Oculta;
        cicloApariciones = StartCoroutine(CicloApariciones());
    }

    IEnumerator CicloApariciones()
    {
        while (true)
        {
            Aparecer();
            yield return new WaitForSeconds(duracionAparicion);

            // Si justo está lanzando un hechizo, lo termina antes de desaparecer
            while (estado == Estado.Lanzando)
            {
                yield return null;
            }

            CambiarVisibilidad(false);
            estado = Estado.Oculta;
            yield return new WaitForSeconds(tiempoEntreApariciones);
        }
    }

    void Aparecer()
    {
        TeletransportarCercaDelJugador();
        CambiarVisibilidad(true);

        if (Random.value < probabilidadObservar)
        {
            estado = Estado.Observando;
            MirarAlJugador();
            ReproducirAnimacion(animacionQuieta);
            Debug.Log("🎲 [Aparición] La bruja eligió: quedarse mirando.");
        }
        else
        {
            estado = Estado.Acechando;
            ataqueElegido = Random.Range(0, 3);
            yaAtacoEnEstaAparicion = false;
            ReproducirAnimacion(animacionCorrer);
            Debug.Log("🎲 [Aparición] La bruja eligió: perseguir.");
        }

        if (miAudioSource != null)
        {
            miAudioSource.Play();
        }
    }

    void DetenerCiclo()
    {
        if (cicloApariciones != null)
        {
            StopCoroutine(cicloApariciones);
            cicloApariciones = null;
        }
    }

    void TeletransportarCercaDelJugador()
    {
        if (jugador == null) return;

        Vector2 circuloAleatorio = Random.insideUnitCircle.normalized * distanciaAparicion;
        Vector3 posicionObjetivo = new Vector3(jugador.position.x + circuloAleatorio.x, jugador.position.y, jugador.position.z + circuloAleatorio.y);

        NavMeshHit hit;
        if (NavMesh.SamplePosition(posicionObjetivo, out hit, 5f, agente.areaMask))
        {
            agente.enabled = true;
            agente.Warp(hit.position);
            agente.enabled = false;
        }
    }

    // ---------- Movimiento ----------

    // Devuelve false si no puede moverse (agente apagado o fuera del NavMesh)
    bool PerseguirJugador()
    {
        if (jugador == null || !agente.enabled || !agente.isOnNavMesh)
        {
            return false;
        }

        agente.SetDestination(jugador.position);
        return true;
    }

    void MirarAlJugador()
    {
        if (jugador == null) return;

        Vector3 direccion = jugador.position - transform.position;
        direccion.y = 0f; // Gira solo en horizontal, sin inclinarse

        if (direccion.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(direccion);
        }
    }

    // ---------- Ataques ----------

    void ChequearDistanciaAtaque()
    {
        if (yaAtacoEnEstaAparicion) return;

        if (Vector3.Distance(transform.position, jugador.position) > distanciaEfecto) return;

        yaAtacoEnEstaAparicion = true;

        // Con la lámpara ya apagada ese hechizo no haría nada
        if (ataqueElegido == 0 && (lamparaJugador == null || !lamparaJugador.lamparaEncendida)) return;

        StartCoroutine(LanzarHechizo());
    }

    IEnumerator LanzarHechizo()
    {
        estado = Estado.Lanzando;
        agente.ResetPath();
        agente.velocity = Vector3.zero;

        Color color = ColorHechizo();
        ReproducirAnimacion(animacionHechizo);
        efectos.IniciarCarga(color);

        yield return EsperarLanzando(tiempoCarga);

        // Se interrumpe si atrapó al jugador o empezó la persecución final
        if (estado != Estado.Lanzando)
        {
            efectos.DetenerCarga();
            yield break;
        }

        efectos.Disparar(color, jugador, AplicarHechizo);

        yield return EsperarLanzando(tiempoRecuperacion);

        if (estado == Estado.Lanzando)
        {
            estado = Estado.Acechando;
            ReproducirAnimacion(animacionCorrer);
        }
    }

    // Espera mirando al jugador; corta antes si cambia de estado
    IEnumerator EsperarLanzando(float segundos)
    {
        while (segundos > 0f && estado == Estado.Lanzando)
        {
            MirarAlJugador();
            segundos -= Time.deltaTime;
            yield return null;
        }
    }

    Color ColorHechizo()
    {
        switch (ataqueElegido)
        {
            case 0: return efectos.colorLampara;
            case 1: return efectos.colorCeguera;
            default: return efectos.colorConfusion;
        }
    }

    // Se llama cuando el proyectil llega al jugador
    void AplicarHechizo()
    {
        if (estado == Estado.Jumpscare) return;

        switch (ataqueElegido)
        {
            case 0:
                AtaqueApagarLampara();
                break;
            case 1:
                AtaqueAfectarVision();
                break;
            case 2:
                AtaqueConfundirCamara();
                break;
        }
    }

    void AtaqueApagarLampara()
    {
        if (lamparaJugador != null && lamparaJugador.lamparaEncendida)
        {
            lamparaJugador.Invoke("ApagarLuz", 0f);

            if (lamparaJugador.canvasFosforos != null)
            {
                lamparaJugador.canvasFosforos.RestarFosforo();
            }

            if (TimeLight.Instance != null)
            {
                TimeLight.Instance.VaciarTemporizador();
            }
            Debug.Log("🎲 [Probabilidad] La bruja eligió: ¡Apagar Lámpara!");
        }
    }

    void AtaqueAfectarVision()
    {
        Debug.Log("🎲 [Probabilidad] La bruja eligió: ¡Cegar al jugador!");
        if (efectoVision != null)
        {
            efectoVision.IniciarCeguera();
        }
    }

    // Sacude la cámara para dar la impresión de confusión o mareo
    void AtaqueConfundirCamara()
    {
        Debug.Log("🎲 [Probabilidad] La bruja eligió: ¡Confundir la cámara!");
        if (confusionCamara != null)
        {
            // Duración: 3.5 segundos | Intensidad: 0.15f
            confusionCamara.ActivarSacudida(3.5f, 0.15f);
        }
    }

    // ---------- Persecución final ----------

    void IniciarPersecucionFinal()
    {
        DetenerCiclo();

        estado = Estado.PersecucionFinal;
        CambiarVisibilidad(true);
        ReproducirAnimacion(animacionCorrer);

        agente.speed = velocidadPersecucionFinal;
        agente.angularSpeed = giroPersecucionFinal;
        agente.acceleration = 30f;

        if (miAudioSource != null)
        {
            miAudioSource.Play();
        }

        Debug.Log("¡¡¡PERSECUCIÓN FINAL INICIADA!!!");
    }

    // Devuelve true si la ruda hizo efecto
    public bool RecibirRuda()
    {
        if (estado != Estado.PersecucionFinal || !agente.enabled || !agente.isOnNavMesh)
        {
            return false;
        }

        StartCoroutine(Espantar());
        return true;
    }

    IEnumerator Espantar()
    {
        estado = Estado.Espantada;
        Debug.Log("¡La ruda espantó a la bruja!");

        agente.ResetPath();
        if (BuscarPuntoHuida(out Vector3 destino))
        {
            agente.SetDestination(destino);
        }

        float tiempoRestante = duracionEspanto;
        bool llego = false;

        while (tiempoRestante > 0f && estado == Estado.Espantada)
        {
            // Al llegar se queda mirando al jugador hasta que pase el efecto
            if (!llego && !agente.pathPending && agente.remainingDistance <= agente.stoppingDistance + 0.5f)
            {
                llego = true;
                agente.ResetPath();
                ReproducirAnimacion(animacionQuieta);
            }

            if (llego)
            {
                MirarAlJugador();
            }

            tiempoRestante -= Time.deltaTime;
            yield return null;
        }

        // Pudo haber caído en las espinas mientras huía
        if (estado == Estado.Espantada)
        {
            estado = Estado.PersecucionFinal;
            ReproducirAnimacion(animacionCorrer);
            Debug.Log("La bruja retoma la persecución.");
        }
    }

    // Prueba primero en dirección opuesta al jugador y después hacia los costados
    bool BuscarPuntoHuida(out Vector3 destino)
    {
        destino = transform.position;
        if (jugador == null) return false;

        Vector3 direccion = transform.position - jugador.position;
        direccion.y = 0f;
        direccion.Normalize();

        NavMeshPath camino = new NavMeshPath();

        foreach (float angulo in new float[] { 0f, 45f, -45f, 90f, -90f })
        {
            Vector3 punto = transform.position + Quaternion.Euler(0f, angulo, 0f) * direccion * distanciaHuida;

            if (NavMesh.SamplePosition(punto, out NavMeshHit hit, 4f, agente.areaMask) &&
                agente.CalculatePath(hit.position, camino) &&
                camino.status == NavMeshPathStatus.PathComplete)
            {
                destino = hit.position;
                return true;
            }
        }

        return false;
    }

    void ComprobarEspinas()
    {
        TrampaEspinas trampa = FindFirstObjectByType<TrampaEspinas>();

        if (trampa == null) return;

        Vector3 haciaTrampa = trampa.transform.position - transform.position;
        float distancia = haciaTrampa.magnitude;
        haciaTrampa.y = 0f;
        bool deFrente = Vector3.Angle(transform.forward, haciaTrampa) < 60f;

        if (distancia <= distanciaTrampa || (distancia <= distanciaSalto && deFrente))
        {
            StartCoroutine(SaltarALasEspinas(trampa));
        }
    }

    IEnumerator SaltarALasEspinas(TrampaEspinas trampa)
    {
        estado = Estado.Saltando;

        Vector3 destino = enredo.PuntoCaida(trampa);
        if (NavMesh.SamplePosition(destino, out NavMeshHit suelo, 2f, agente.areaMask))
        {
            destino.y = suelo.position.y;
        }

        // Desde acá la mueve el salto, no el NavMesh
        agente.enabled = false;

        if (animatorBruja == null)
        {
            Debug.LogError("No está asignado el Animator de la bruja.");
            yield return enredo.Saltar(destino, trampa);
            estado = Estado.Atrapada;
            yield break;
        }

        // El gesto del hechizo levanta los brazos: sirve para abalanzarse
        animatorBruja.CrossFadeInFixedTime(animacionHechizo, 0.1f, 0, 0.3f);
        yield return enredo.Saltar(destino, trampa);

        estado = Estado.Atrapada;
        AgrandarColliderAtrapada();
        Debug.Log("¡La bruja quedó atrapada en las espinas!");

        // Cae de rodillas y ahí empieza a forcejear
        animatorBruja.CrossFadeInFixedTime(animacionCaida, 0.08f, 0, 0.35f);
        yield return new WaitForSeconds(0.3f);

        if (estado == Estado.Atrapada)
        {
            enredo.Enredar(trampa, animatorBruja, animacionCaida);
        }
    }

    // De rodillas la cabeza queda más adelante: así el agua bendita también le pega ahí
    void AgrandarColliderAtrapada()
    {
        if (miCollider is BoxCollider caja)
        {
            caja.center += Vector3.forward * 0.3f;
            caja.size += Vector3.forward * 0.5f;
        }
    }

    public void RecibirAguaBendita(InventarioJugador inventarioJugador)
    {
        if (estado != Estado.Atrapada)
        {
            return;
        }

        inventarioJugador.ConsumirObjetoSeleccionado();

        Debug.Log("¡La bruja recibió el Agua Bendita!");
        DerrotarBruja();
    }

    void DerrotarBruja()
    {
        estado = Estado.Derrotada;
        enredo.Soltar();
        CambiarVisibilidad(false);

        Debug.Log("¡La bruja fue derrotada!");
        AlSerDerrotada?.Invoke();
    }

    // Al cargar un checkpoint posterior a la pelea: también abre la barrera
    public void RestaurarDerrota()
    {
        DerrotarBruja();
    }

    // ---------- Contacto con el jugador ----------

    void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Player") || collision.transform == jugador)
        {
            EjecutarSusto();
        }
    }

    void EjecutarSusto()
    {
        bool puedeAtrapar = estado == Estado.Acechando ||
            estado == Estado.Lanzando ||
            estado == Estado.Observando ||
            estado == Estado.PersecucionFinal;

        if (miJumpscare == null || !puedeAtrapar)
        {
            return;
        }

        DetenerCiclo();
        estado = Estado.Jumpscare;
        agente.enabled = false;

        if (miCollider != null) miCollider.enabled = false;

        miJumpscare.ActivarJumpscareManualmente();
    }

    // ---------- Auxiliares ----------

    // Enciende o apaga el modelo, el agente y el collider
    void CambiarVisibilidad(bool visible)
    {
        foreach (var r in renderers)
        {
            if (r != null && !(r is ParticleSystemRenderer))
                r.enabled = visible;
        }

        agente.enabled = visible;

        if (miCollider != null)
        {
            miCollider.enabled = visible;
        }
    }

    void ReproducirAnimacion(string nombre)
    {
        if (animatorBruja == null)
        {
            Debug.LogError("No está asignado el Animator de la bruja.");
            return;
        }

        animatorBruja.Play(nombre, 0, 0f);
        animatorBruja.Update(0f);
    }
}

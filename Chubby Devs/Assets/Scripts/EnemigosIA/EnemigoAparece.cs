using UnityEngine;
using UnityEngine.AI;
using System.Collections;

public class EnemigoAparece : MonoBehaviour
{
    private enum Estado
    {
        Dormida,          // Todavía no se activó la IA
        Oculta,           // Entre una aparición y la siguiente
        Acechando,        // Visible, persigue al jugador y puede atacar
        Observando,       // Visible, quieta, mirando al jugador
        PersecucionFinal, // El jugador tiene los 3 objetos
        Atrapada,         // Cayó en las espinas, espera el agua bendita
        Derrotada,
        Jumpscare         // Atrapó al jugador
    }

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

    [Header("Persecución Final")]
    public InventarioJugador inventario;
    public float velocidadPersecucionFinal = 6f;
    public float giroPersecucionFinal = 720f;
    public float distanciaTrampa = 1.5f;

    [Header("Animaciones de la Bruja")]
    public Animator animatorBruja;
    public string animacionCorrer = "RUN";
    public string animacionQuieta = "IDLE";
    public string animacionCaida = "DEATH";

    private Estado estado = Estado.Dormida;
    private int ataqueElegido;
    private bool yaAtacoEnEstaAparicion = false;
    private Coroutine cicloApariciones;

    private NavMeshAgent agente;
    private Renderer[] renderers;
    private JumpTrigger miJumpscare;
    private Collider miCollider;
    private AudioSource miAudioSource;

    void Start()
    {
        agente = GetComponent<NavMeshAgent>();
        renderers = GetComponentsInChildren<Renderer>();
        miJumpscare = GetComponent<JumpTrigger>();
        miCollider = GetComponent<Collider>();
        miAudioSource = GetComponent<AudioSource>();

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
        }
    }

    bool EnCicloNormal()
    {
        return estado == Estado.Oculta || estado == Estado.Acechando || estado == Estado.Observando;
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

    void ComprobarEspinas()
    {
        TrampaEspinas trampa = FindFirstObjectByType<TrampaEspinas>();

        if (trampa != null && Vector3.Distance(transform.position, trampa.transform.position) <= distanciaTrampa)
        {
            AtraparBruja();
        }
    }

    void AtraparBruja()
    {
        estado = Estado.Atrapada;

        agente.isStopped = true;
        agente.velocity = Vector3.zero;

        ReproducirAnimacion(animacionCaida);

        Debug.Log("¡La bruja quedó atrapada en las espinas!");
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
        CambiarVisibilidad(false);

        Debug.Log("¡La bruja fue derrotada!");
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

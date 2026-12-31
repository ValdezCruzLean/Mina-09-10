using UnityEngine;

// Trigger al final de un escenario: al cruzarlo se descarga el actual y se carga el siguiente.
[RequireComponent(typeof(BoxCollider))]
public class ZonaTransicion : MonoBehaviour
{
    [Header("Destino")]
    [Tooltip("Nombre de la escena siguiente (tiene que estar en Build Settings)")]
    public string escenaDestino;
    [Tooltip("Id del PuntoEntrada donde aparece el jugador")]
    public string puntoDestino = "Inicio";
    [Tooltip("Nombre que se muestra en el mapa")]
    public string nombreVisible = "Siguiente zona";

    [Header("Bloqueo")]
    [Tooltip("No deja pasar hasta derrotar al enemigo de este escenario")]
    public bool requiereDerrotarJefe = true;
    [Tooltip("Enemigo de este escenario. Si queda vacío, lo busca en la escena")]
    public MonoBehaviour jefe;
    public string mensajeBloqueado = "Algo te impide avanzar. Todavía no terminaste acá.";

    [Header("Estilo Half-Life")]
    [Tooltip("Conserva la posición exacta respecto de la zona. Usar solo si los dos escenarios " +
        "comparten el mismo tramo de geometría alrededor de la zona y del PuntoEntrada")]
    public bool conservarPosicionRelativa = false;

    public bool Bloqueada { get; private set; }

    private IJefe jefeActual;

    void Reset()
    {
        BoxCollider caja = GetComponent<BoxCollider>();
        caja.isTrigger = true;
        caja.size = new Vector3(6f, 4f, 2f);
    }

    void Start()
    {
        if (!requiereDerrotarJefe)
        {
            return;
        }

        Bloqueada = true;
        jefeActual = jefe != null ? jefe as IJefe : BuscarJefe();

        if (jefeActual == null)
        {
            Debug.LogError("ZonaTransicion: no hay ningún enemigo con IJefe en la escena, el paso queda bloqueado.", this);
            return;
        }

        jefeActual.AlSerDerrotada += Desbloquear;
    }

    void OnDestroy()
    {
        if (jefeActual != null)
        {
            jefeActual.AlSerDerrotada -= Desbloquear;
        }
    }

    IJefe BuscarJefe()
    {
        foreach (MonoBehaviour script in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (script is IJefe encontrado)
            {
                return encontrado;
            }
        }
        return null;
    }

    public void Desbloquear()
    {
        Bloqueada = false;
    }

    void OnTriggerEnter(Collider other)
    {
        if (Bloqueada && other.CompareTag("Player") && OnboardingManager.Instance != null)
        {
            OnboardingManager.Instance.MostrarConsejo(mensajeBloqueado);
        }
    }

    // Stay en lugar de Enter: también sirve si se desbloquea con el jugador adentro
    void OnTriggerStay(Collider other)
    {
        if (!Bloqueada && !GestorNiveles.Viajando && other.CompareTag("Player"))
        {
            GestorNiveles.Viajar(escenaDestino, puntoDestino, conservarPosicionRelativa ? transform : null);
        }
    }

    void OnDrawGizmos()
    {
        BoxCollider caja = GetComponent<BoxCollider>();
        if (caja == null) return;

        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0f, 1f, 0.4f, 0.25f);
        Gizmos.DrawCube(caja.center, caja.size);
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(caja.center, caja.size);
    }
}

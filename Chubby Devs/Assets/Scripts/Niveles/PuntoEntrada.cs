using UnityEngine;

// Marca dónde aparece el jugador al llegar a un escenario (mira hacia la flecha azul, eje Z).
public class PuntoEntrada : MonoBehaviour
{
    [Tooltip("Tiene que coincidir con el 'Punto Destino' de la ZonaTransicion")]
    public string id = "Inicio";

    [Header("Solo para probar en el editor")]
    [Tooltip("Al darle Play directamente a este escenario, carga primero la escena que tiene al jugador")]
    public string escenaDelJugador = "Predio-Prueba";

#if UNITY_EDITOR
    void Start()
    {
        bool hayJugador = FindFirstObjectByType<FirstPersonController>(FindObjectsInactive.Include) != null;

        if (!hayJugador && !GestorNiveles.Viajando && !string.IsNullOrEmpty(escenaDelJugador))
        {
            GestorNiveles.ProbarEscenario(escenaDelJugador, gameObject.scene.name, id);
        }
    }
#endif

    void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, 0.5f);
        Gizmos.DrawRay(transform.position, transform.forward * 2f);
    }
}

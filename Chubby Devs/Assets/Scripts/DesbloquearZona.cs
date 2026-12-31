using UnityEngine;

// Corre antes que el resto para apagar la zona siguiente apenas arranca la escena
[DefaultExecutionOrder(-200)]
public class DesbloquearZona : MonoBehaviour
{
    [Tooltip("Si queda vacío, la busca en la escena")]
    public EnemigoAparece bruja;

    [Tooltip("Zona del próximo enemigo: se apaga al empezar y se enciende al abrir la barrera. " +
        "En el editor dejala activada para poder trabajar en ella")]
    public GameObject zonaSiguiente;

    void Awake()
    {
        if (zonaSiguiente != null)
        {
            zonaSiguiente.SetActive(false);
        }
    }

    void Start()
    {
        if (bruja == null)
        {
            bruja = FindFirstObjectByType<EnemigoAparece>(FindObjectsInactive.Include);
        }

        if (bruja == null)
        {
            Debug.LogError("DesbloquearZona: no hay bruja en la escena, la barrera no se va a abrir.");
            return;
        }

        bruja.AlSerDerrotada += AbrirCamino;
    }

    void OnDestroy()
    {
        if (bruja != null)
        {
            bruja.AlSerDerrotada -= AbrirCamino;
        }
    }

    public void AbrirCamino()
    {
        Debug.Log("¡Zona desbloqueada! Desactivando pared...");
        
        if (zonaSiguiente != null)
        {
            zonaSiguiente.SetActive(true);
        }

        gameObject.SetActive(false); 
    }
}

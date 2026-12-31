using UnityEngine;

public class DesbloquearZona : MonoBehaviour
{
    [Tooltip("Si queda vacío, la busca en la escena")]
    public EnemigoAparece bruja;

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
        
        gameObject.SetActive(false); 
    }
}

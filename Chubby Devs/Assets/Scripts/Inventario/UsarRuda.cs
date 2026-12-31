using UnityEngine;

public class UsarRuda : MonoBehaviour
{
    public InventarioJugador inventario;
    public EnemigoAparece bruja;

    [Tooltip("Distancia máxima a la bruja para que la ruda haga efecto")]
    public float distanciaUso = 8f;

    // Unity lo llama al agregar el componente: completa las referencias solo
    void Reset()
    {
        inventario = FindFirstObjectByType<InventarioJugador>();
        bruja = FindFirstObjectByType<EnemigoAparece>();
    }

    void Update()
    {
        if (MapController.BloqueaMenus) return; // El clic es para el mapa

        if (Input.GetKeyDown(KeyCode.Mouse0))
        {
            Usar();
        }
    }

    void Usar()
    {
        if (inventario == null || bruja == null || !inventario.TieneSeleccionado(TipoObjeto.Ruda))
        {
            return;
        }

        inventario.Mano.AnimarUso(TipoObjeto.Ruda);

        // No hace falta apuntar: alcanza con que la bruja esté cerca
        if (Vector3.Distance(transform.position, bruja.transform.position) > distanciaUso)
        {
            Debug.Log("La bruja está demasiado lejos para usar la ruda.");
            return;
        }

        // Solo se gasta si hizo efecto
        if (bruja.RecibirRuda())
        {
            inventario.ConsumirObjetoSeleccionado();
        }
    }
}

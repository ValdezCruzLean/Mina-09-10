using UnityEngine;

public class UsarAguaBendita : MonoBehaviour
{
    public Camera camaraJugador;
    public InventarioJugador inventario;

    public float distanciaUso = 5f;

    void Update()
    {
        if (MapController.BloqueaMenus) return; // El clic es para el mapa

        if (Input.GetKeyDown(KeyCode.Mouse0))
        {
            UsarAgua();
        }
    }

    void UsarAgua()
    {
        if (inventario == null)
        {
            return;
        }

        GameObject objetoSeleccionado = null;

        if (inventario.slotSeleccionado == 1)
        {
            objetoSeleccionado = inventario.objetoSlot1;
        }
        else if (inventario.slotSeleccionado == 2)
        {
            objetoSeleccionado = inventario.objetoSlot2;
        }
        else if (inventario.slotSeleccionado == 3)
        {
            objetoSeleccionado = inventario.objetoSlot3;
        }

        if (objetoSeleccionado == null)
        {
            return;
        }

        ObjetoInventario objetoInventario = objetoSeleccionado.GetComponent<ObjetoInventario>();

        if (objetoInventario == null)
        {
            return;
        }

        if (objetoInventario.tipo != TipoObjeto.AguaBendita)
        {
            return;
        }

        inventario.Mano.AnimarUso(TipoObjeto.AguaBendita);

        Ray rayo = new Ray(
            camaraJugador.transform.position,
            camaraJugador.transform.forward
        );

        RaycastHit hit;

        // Ignora triggers: el de las espinas tapa a la bruja cuando está enredada
        if (Physics.Raycast(rayo, out hit, distanciaUso, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            EnemigoAparece bruja = hit.collider.GetComponentInParent<EnemigoAparece>();

            if (bruja != null)
            {
                bruja.RecibirAguaBendita(inventario);
            }
        }
    }
}

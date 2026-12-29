using UnityEngine;

public class FinalBruja : MonoBehaviour
{
    public EnemigoAparece bruja;
    public ColocarEspinas colocarEspinas;

    private bool jugadorLlego = false;

    // Stay en lugar de Enter: si la persecución empieza con el jugador
    // ya parado dentro del trigger, también se detecta
    private void OnTriggerStay(Collider other)
    {
        if (jugadorLlego || !other.CompareTag("Player"))
        {
            return;
        }

        if (bruja == null || !bruja.EnPersecucionFinal)
        {
            return;
        }

        jugadorLlego = true;

        colocarEspinas.puedeColocar = true;

        Debug.Log("El jugador llegó al lugar final. ¡Puede preparar la trampa!");
    }
}

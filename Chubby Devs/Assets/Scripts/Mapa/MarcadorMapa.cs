using UnityEngine;

// Ponelo en cualquier objeto para que aparezca en el mapa (por ejemplo, el objetivo actual).
// Mientras el objeto esté desactivado no se muestra.
public class MarcadorMapa : MonoBehaviour
{
    public string nombre = "Objetivo";
    public Color color = new Color(1f, 0.8f, 0.2f);
}

using UnityEngine;

// Mapa de un escenario. Se guardan en Assets/Resources/Mapas y se eligen por nombre de escena.
[CreateAssetMenu(fileName = "Mapa-Escenario", menuName = "Mapa/Datos de mapa")]
public class DatosMapa : ScriptableObject
{
    public enum Eje { X, Z }

    [System.Serializable]
    public class Area
    {
        [Tooltip("Igual al 'Building Name' del componente Edificio")]
        public string edificio;
        [Tooltip("Tilde de la lista que indica que está completo (puede quedar vacío)")]
        public string tilde;
        [Tooltip("Rectángulo sobre la imagen, de 0 a 1, desde abajo a la izquierda")]
        public Rect rect;
    }

    public string titulo;
    public Sprite imagen;
    [Tooltip("Nombres de las escenas que usan este mapa")]
    public string[] escenas;

    [Header("Relación con el mundo")]
    [Tooltip("Eje del mundo que en la imagen va de izquierda a derecha")]
    public Eje ejeHorizontal = Eje.X;
    [Tooltip("Coordenada del mundo que corresponde a cada borde de la imagen")]
    public float mundoIzquierda;
    public float mundoDerecha = 100f;
    public float mundoAbajo;
    public float mundoArriba = 100f;

    public Area[] areas;

    // Posición sobre la imagen, de 0 a 1 (puede pasarse si está fuera del mapa)
    public Vector2 AMapa(Vector3 mundo)
    {
        float horizontal = ejeHorizontal == Eje.X ? mundo.x : mundo.z;
        float vertical = ejeHorizontal == Eje.X ? mundo.z : mundo.x;

        return new Vector2(
            (horizontal - mundoIzquierda) / (mundoDerecha - mundoIzquierda),
            (vertical - mundoAbajo) / (mundoArriba - mundoAbajo));
    }

    public static DatosMapa ParaEscena(string escena)
    {
        foreach (DatosMapa datos in Resources.LoadAll<DatosMapa>("Mapas"))
        {
            if (datos.escenas != null && System.Array.IndexOf(datos.escenas, escena) >= 0)
            {
                return datos;
            }
        }
        return null;
    }
}

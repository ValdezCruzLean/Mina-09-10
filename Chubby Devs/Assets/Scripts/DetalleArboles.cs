using UnityEngine;

// Unity no guarda treeLODBiasMultiplier en la escena, así que se aplica desde acá.
// La "Tree Distance" del terreno no sirve con estos árboles: usan LODGroup y la ignoran.
[ExecuteAlways]
[RequireComponent(typeof(Terrain))]
public class DetalleArboles : MonoBehaviour
{
    [Tooltip("1 = calidad original. Más bajo = árboles lejanos más simples y mejor rendimiento. " +
        "Por debajo de 0.2 empiezan a desaparecer árboles del fondo")]
    [Range(0.05f, 1f)]
    public float detalle = 0.25f;

    void OnEnable()
    {
        Aplicar();
    }

    void OnValidate()
    {
        Aplicar();
    }

    void OnDisable()
    {
        GetComponent<Terrain>().treeLODBiasMultiplier = 1f;
    }

    void Aplicar()
    {
        GetComponent<Terrain>().treeLODBiasMultiplier = detalle;
    }
}

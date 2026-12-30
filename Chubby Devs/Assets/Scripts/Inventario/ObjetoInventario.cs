using UnityEngine;

public class ObjetoInventario : MonoBehaviour
{
   public TipoObjeto tipo;

   void Start()
   {
       if (GetComponent<BrilloObjeto>() == null)
       {
           gameObject.AddComponent<BrilloObjeto>();
       }
   }
}

public enum TipoObjeto
{
    Espinas,
    AguaBendita,
    Ruda
}

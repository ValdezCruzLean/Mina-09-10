using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Brillo amarillo de los objetos que se usan contra la bruja.
// ObjetoInventario lo agrega solo si falta. Se dibuja encima del modelo,
// así que no hace falta cambiarle el material.
public class BrilloObjeto : MonoBehaviour
{
    public const string NombreCapa = "Brillo (runtime)";

    [ColorUsage(false, true)]
    public Color color = new Color(2.6f, 1.9f, 0.2f);
    [Range(0f, 1f), Tooltip("Brillo del borde cuando no está pasando la franja")]
    public float contorno = 0.25f;

    [Header("Luz")]
    public Color colorLuz = new Color(1f, 0.8f, 0.25f);
    public float intensidadLuz = 3f;
    public float alcanceLuz = 1.5f;

    private readonly List<Material> materiales = new List<Material>();
    private Light luz;

    void Start()
    {
        Shader shader = Resources.Load<Shader>("BrilloObjeto");
        if (shader == null)
        {
            Debug.LogError("Falta el shader Resources/BrilloObjeto.");
            return;
        }

        Bounds limites = new Bounds(transform.position, Vector3.zero);
        bool primero = true;

        foreach (MeshRenderer original in GetComponentsInChildren<MeshRenderer>())
        {
            MeshFilter filtro = original.GetComponent<MeshFilter>();
            if (!original.enabled || filtro == null || filtro.sharedMesh == null) continue;

            CrearCapa(original, filtro.sharedMesh, shader);

            if (primero) limites = original.bounds;
            else limites.Encapsulate(original.bounds);
            primero = false;
        }

        luz = new GameObject("Luz brillo").AddComponent<Light>();
        luz.transform.SetParent(transform);
        luz.transform.position = limites.center + Vector3.up * (limites.extents.y + 0.15f);
        luz.type = LightType.Point;
        luz.color = colorLuz;
        luz.range = alcanceLuz;
        luz.intensity = intensidadLuz;
    }

    void Update()
    {
        if (luz != null)
        {
            luz.intensity = intensidadLuz * (0.75f + 0.25f * Mathf.Sin(Time.time * 2.5f));
        }
    }

    void OnDestroy()
    {
        foreach (Material material in materiales)
        {
            Destroy(material);
        }
    }

    void CrearCapa(MeshRenderer original, Mesh malla, Shader shader)
    {
        GameObject capa = new GameObject(NombreCapa);
        capa.layer = original.gameObject.layer;
        capa.transform.SetParent(original.transform, false);
        capa.AddComponent<MeshFilter>().sharedMesh = malla;

        Material[] originales = original.sharedMaterials;
        Material[] brillos = new Material[malla.subMeshCount];

        for (int i = 0; i < brillos.Length; i++)
        {
            Material brillo = new Material(shader);
            brillo.SetColor("_ColorBrillo", color);
            brillo.SetFloat("_Contorno", contorno);

            if (i < originales.Length)
            {
                CopiarRecorte(originales[i], brillo);
            }

            brillos[i] = brillo;
            materiales.Add(brillo);
        }

        MeshRenderer render = capa.AddComponent<MeshRenderer>();
        render.sharedMaterials = brillos;
        render.shadowCastingMode = ShadowCastingMode.Off;
        render.receiveShadows = false;
    }

    // Las hojas son planos con transparencia: el brillo tiene que respetarla
    void CopiarRecorte(Material original, Material brillo)
    {
        if (original == null || !original.IsKeywordEnabled("_ALPHATEST_ON")) return;

        string textura = original.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
        if (!original.HasProperty(textura) || original.GetTexture(textura) == null) return;

        brillo.SetTexture("_MainTex", original.GetTexture(textura));
        brillo.SetTextureScale("_MainTex", original.GetTextureScale(textura));
        brillo.SetTextureOffset("_MainTex", original.GetTextureOffset(textura));
        brillo.SetFloat("_Cutoff", original.HasProperty("_Cutoff") ? original.GetFloat("_Cutoff") : 0.5f);
    }
}

using UnityEngine;

// Íconos simples generados por código, blancos para teñirlos desde Image.color.
public static class IconosMapa
{
    private const int LADO = 64;

    private static Sprite circulo, anillo, cuadrado, rombo, flecha;

    public static Sprite Circulo => circulo != null ? circulo : circulo = Crear(p => 0.9f - p.magnitude);
    public static Sprite Anillo => anillo != null ? anillo : anillo = Crear(p => 0.26f - Mathf.Abs(p.magnitude - 0.7f));
    public static Sprite Cuadrado => cuadrado != null ? cuadrado : cuadrado = Crear(p => 0.8f - Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)));
    public static Sprite Rombo => rombo != null ? rombo : rombo = Crear(p => 0.9f - Mathf.Abs(p.x) - Mathf.Abs(p.y));

    // Punta hacia arriba con una muesca abajo
    public static Sprite Flecha => flecha != null ? flecha : flecha = Crear(p =>
        Mathf.Min(0.9f - p.y - Mathf.Abs(p.x) * 2.4f, p.y + 0.9f - (0.7f - Mathf.Abs(p.x)) * 0.7f));

    // forma: positiva adentro y negativa afuera, con coordenadas de -1 a 1.
    // Lleva un borde oscuro para que se distinga sobre cualquier fondo.
    static Sprite Crear(System.Func<Vector2, float> forma)
    {
        Texture2D textura = new Texture2D(LADO, LADO, TextureFormat.RGBA32, false);
        textura.wrapMode = TextureWrapMode.Clamp;

        float pixel = 2f / LADO;
        for (int y = 0; y < LADO; y++)
        {
            for (int x = 0; x < LADO; x++)
            {
                Vector2 punto = new Vector2((x + 0.5f) * pixel - 1f, (y + 0.5f) * pixel - 1f);
                float distancia = forma(punto) / pixel;
                float brillo = Mathf.Clamp01((distancia - 4f) / 2f);
                textura.SetPixel(x, y, new Color(brillo, brillo, brillo, Mathf.Clamp01(distancia)));
            }
        }

        textura.Apply();
        return Sprite.Create(textura, new Rect(0f, 0f, LADO, LADO), new Vector2(0.5f, 0.5f));
    }
}

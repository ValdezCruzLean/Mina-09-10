using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Menú "Escenarios": crea la escena del próximo enemigo y la conecta con la que está abierta.
public class CreadorDeEscenarios : EditorWindow
{
    private const string CARPETA = "Assets/Scenes/Escenas-NuevoPrototipo";

    private string nombre = "Escenario-2";
    private bool requiereJefe = true;

    [MenuItem("Escenarios/Crear siguiente escenario...")]
    static void Abrir()
    {
        GetWindow<CreadorDeEscenarios>(true, "Crear siguiente escenario").minSize = new Vector2(420f, 170f);
    }

    [MenuItem("Escenarios/Agregar la escena abierta a Build Settings")]
    static void AgregarActual()
    {
        AgregarABuild(SceneManager.GetActiveScene().path);
    }

    void OnGUI()
    {
        Scene actual = SceneManager.GetActiveScene();

        EditorGUILayout.HelpBox(
            $"Crea una escena nueva y agrega en '{actual.name}' una ZonaTransicion que lleva a ella. " +
            "La zona aparece donde está mirando la vista de escena; después movela a donde quieras. " +
            "No borra ni mueve nada de lo que ya tenés.", MessageType.Info);

        nombre = EditorGUILayout.TextField("Nombre del escenario", nombre).Trim();
        requiereJefe = EditorGUILayout.Toggle("Exigir derrotar al enemigo", requiereJefe);

        string ruta = $"{CARPETA}/{nombre}.unity";
        string error = null;
        if (EditorApplication.isPlayingOrWillChangePlaymode) error = "Salí del modo Play primero.";
        else if (string.IsNullOrEmpty(actual.path)) error = "Guardá primero la escena abierta.";
        else if (nombre == "" || nombre.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) error = "El nombre no es válido.";
        else if (File.Exists(ruta)) error = "Ya existe un escenario con ese nombre.";

        if (error != null) EditorGUILayout.HelpBox(error, MessageType.Warning);

        using (new EditorGUI.DisabledScope(error != null))
        {
            if (GUILayout.Button("Crear y conectar", GUILayout.Height(30f)))
            {
                Crear(actual, ruta);
                Close();
            }
        }
    }

    void Crear(Scene actual, string ruta)
    {
        // Copia el ambiente para que el escenario nuevo no arranque con otro clima
        Material cielo = RenderSettings.skybox;
        bool niebla = RenderSettings.fog;
        Color colorNiebla = RenderSettings.fogColor;
        FogMode modoNiebla = RenderSettings.fogMode;
        float densidad = RenderSettings.fogDensity;
        float nieblaInicio = RenderSettings.fogStartDistance;
        float nieblaFin = RenderSettings.fogEndDistance;
        var modoAmbiente = RenderSettings.ambientMode;
        Color ambiente = RenderSettings.ambientLight;
        float intensidad = RenderSettings.ambientIntensity;

        Directory.CreateDirectory(CARPETA);
        Scene nueva = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(nueva);

        RenderSettings.skybox = cielo;
        RenderSettings.fog = niebla;
        RenderSettings.fogColor = colorNiebla;
        RenderSettings.fogMode = modoNiebla;
        RenderSettings.fogDensity = densidad;
        RenderSettings.fogStartDistance = nieblaInicio;
        RenderSettings.fogEndDistance = nieblaFin;
        RenderSettings.ambientMode = modoAmbiente;
        RenderSettings.ambientLight = ambiente;
        RenderSettings.ambientIntensity = intensidad;

        GameObject piso = GameObject.CreatePrimitive(PrimitiveType.Plane);
        piso.name = "Piso provisorio";
        piso.transform.localScale = new Vector3(10f, 1f, 10f);

        Light luz = new GameObject("Directional Light").AddComponent<Light>();
        luz.type = LightType.Directional;
        luz.intensity = 0.3f;
        luz.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        // Misma altura sobre el piso que tiene el jugador en Predio-Prueba
        PuntoEntrada entrada = new GameObject("PuntoEntrada").AddComponent<PuntoEntrada>();
        entrada.transform.position = new Vector3(0f, 1.01f, 0f);
        entrada.escenaDelJugador = actual.name;

        bool guardada = EditorSceneManager.SaveScene(nueva, ruta);
        SceneManager.SetActiveScene(actual);
        EditorSceneManager.CloseScene(nueva, true);

        if (!guardada)
        {
            Debug.LogError($"No se pudo guardar {ruta}.");
            return;
        }

        AgregarABuild(actual.path);
        AgregarABuild(ruta);

        // AddComponent llama a Reset: agrega el BoxCollider y lo deja como trigger
        GameObject objeto = new GameObject($"ZonaTransicion a {nombre}");
        ZonaTransicion zona = objeto.AddComponent<ZonaTransicion>();
        zona.escenaDestino = nombre;
        zona.nombreVisible = nombre;
        zona.requiereDerrotarJefe = requiereJefe;
        if (SceneView.lastActiveSceneView != null)
        {
            objeto.transform.position = SceneView.lastActiveSceneView.pivot;
        }

        Undo.RegisterCreatedObjectUndo(objeto, "Crear zona de transición");
        EditorSceneManager.MarkSceneDirty(actual);
        Selection.activeGameObject = objeto;
        EditorGUIUtility.PingObject(objeto);
        Debug.Log($"Escenario creado en {ruta}. Ubicá la zona de transición y guardá la escena.");
    }

    // Siempre al final: hay scripts que cargan escenas por número
    static void AgregarABuild(string ruta)
    {
        if (string.IsNullOrEmpty(ruta)) return;

        var escenas = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        EditorBuildSettingsScene existente = escenas.Find(e => e.path == ruta);

        if (existente != null && existente.enabled) return;

        if (existente != null) escenas.Remove(existente);
        escenas.Add(new EditorBuildSettingsScene(ruta, true));
        EditorBuildSettings.scenes = escenas.ToArray();
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public class DatosPartida
{
    public string escena;
    public Vector3 posicion;
    public float giro;

    // Lámpara
    public bool tieneLampara;
    public int aceite;
    public bool lamparaEncendida;
    public bool barraVisible;
    public float segundosLampara;

    // Onboarding
    public bool habloConYuyo;
    public bool yuyoSeFue;
    public bool vioConsejoAceite;
    public bool vioConsejoMapa;
    public bool vioConsejoNotas;

    // Progreso
    public int objetosEncontrados;
    public List<string> recogidos = new List<string>();
    public List<string> inventario = new List<string>();
    public List<string> edificiosVisitados = new List<string>();
    public bool brujaDespierta;
    public bool brujaDerrotada;
}

// El archivo con el progreso y las cargas desde los menús.
// Lo que se guarda de la escena lo decide PuntosDeGuardado.
public static class Partida
{
    private const string CLAVE_COMPLETO = "UltimoGuardadoCompleto";

    // Escena de juego con checkpoints en la que se está jugando
    private static string escenaEnJuego;
    // Evita que una partida nueva, al perder, retome el guardado de otra anterior
    private static bool guardadoDeEstaPartida;
    private static DatosPartida pendiente;

    static string Ruta => Path.Combine(Application.persistentDataPath, "partida.json");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reiniciar()
    {
        escenaEnJuego = null;
        guardadoDeEstaPartida = false;
        pendiente = null;
        SceneManager.sceneLoaded -= AlCargarEscena;
        SceneManager.sceneLoaded += AlCargarEscena;
    }

    // En las escenas de juego sin checkpoints los menús siguen funcionando como siempre
    static void AlCargarEscena(Scene escena, LoadSceneMode modo)
    {
        // No comparar con Single: al dar Play en el editor, Unity informa otro valor
        if (modo == LoadSceneMode.Additive) return;

        if (UnityEngine.Object.FindFirstObjectByType<PuntosDeGuardado>() != null)
        {
            escenaEnJuego = escena.name;
            guardadoDeEstaPartida = pendiente != null;
        }
        else if (UnityEngine.Object.FindFirstObjectByType<FirstPersonController>(FindObjectsInactive.Include) != null)
        {
            escenaEnJuego = null;
            guardadoDeEstaPartida = false;
        }
    }

    public static bool Guardar(DatosPartida datos)
    {
        try
        {
            // Primero a un temporal: si se corta la luz no se rompe el guardado anterior
            string temporal = Ruta + ".tmp";
            File.WriteAllText(temporal, JsonUtility.ToJson(datos, true));
            if (File.Exists(Ruta)) File.Replace(temporal, Ruta, null);
            else File.Move(temporal, Ruta);
        }
        catch (Exception error)
        {
            Debug.LogError("No se pudo guardar la partida: " + error.Message);
            return false;
        }

        guardadoDeEstaPartida = true;
        PlayerPrefs.SetInt(CLAVE_COMPLETO, 1);
        PlayerPrefs.Save();
        return true;
    }

    // Lo llama el guardado viejo (solo posición) para que "Cargar" use el más reciente
    public static void UsarGuardadoSimple()
    {
        PlayerPrefs.SetInt(CLAVE_COMPLETO, 0);
    }

    static DatosPartida Leer()
    {
        if (!File.Exists(Ruta)) return null;

        try
        {
            DatosPartida datos = JsonUtility.FromJson<DatosPartida>(File.ReadAllText(Ruta));
            return datos != null && !string.IsNullOrEmpty(datos.escena) ? datos : null;
        }
        catch (Exception error)
        {
            Debug.LogError("El guardado está dañado, se ignora: " + error.Message);
            return null;
        }
    }

    // Botón "Cargar" del menú. Devuelve false si no hay un guardado completo
    public static bool Cargar()
    {
        if (PlayerPrefs.GetInt(CLAVE_COMPLETO, 0) == 0) return false;

        DatosPartida datos = Leer();
        return datos != null && IrA(datos.escena, datos);
    }

    // Botón "Reiniciar" al perder: vuelve al último checkpoint, o al principio si no hubo.
    // Devuelve false si se perdió en una escena sin checkpoints
    public static bool Reintentar()
    {
        if (string.IsNullOrEmpty(escenaEnJuego)) return false;

        DatosPartida datos = guardadoDeEstaPartida ? Leer() : null;
        return IrA(datos != null ? datos.escena : escenaEnJuego, datos);
    }

    static bool IrA(string escena, DatosPartida datos)
    {
        if (!Application.CanStreamedLevelBeLoaded(escena))
        {
            Debug.LogError($"La escena '{escena}' no está en Build Settings, no se puede cargar la partida.");
            return false;
        }

        pendiente = datos;
        SceneManager.LoadScene(escena);
        return true;
    }

    // Lo que hay que restaurar en la escena que se acaba de cargar, o null
    public static DatosPartida TomarPendiente(string escena)
    {
        DatosPartida datos = pendiente;
        pendiente = null;
        return datos != null && datos.escena == escena ? datos : null;
    }
}

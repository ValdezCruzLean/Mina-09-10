// Lo implementa cada enemigo principal de un escenario.
// ZonaTransicion lo escucha para habilitar el paso al siguiente nivel.
public interface IJefe
{
    event System.Action AlSerDerrotada;
}

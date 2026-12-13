namespace PM2E330036;

public class Sucursal
{
    public string Nombre { get; set; }
    public Location Ubicacion { get; set; }

    public Sucursal(string nombre, double latitud, double longitud)
    {
        Nombre = nombre;
        Ubicacion = new Location(latitud, longitud);
    }
}
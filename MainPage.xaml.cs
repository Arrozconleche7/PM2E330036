using Microsoft.Maui.Controls.Maps;
using Microsoft.Maui.Maps;

namespace PM2E330036;

public partial class MainPage : ContentPage
{
    private readonly List<Sucursal> _sucursales;
    private readonly Location _ubicacionJuticalpa = new Location(14.6667, -86.2167);
    private Location? _ultimaUbicacion;
    private bool _mapaInicializado = false;

    public MainPage()
    {
        InitializeComponent();

        // PARTE II.1: Lista con las 3 sucursales de la ferretería
        _sucursales = new List<Sucursal>
        {
            new Sucursal("Tegucigalpa", 14.0723, -87.1921),
            new Sucursal("Juticalpa", 14.6667, -86.2167),
            new Sucursal("Catacamas", 14.8333, -85.8833)
        };

        // Poner un pin por cada sucursal
        foreach (var sucursal in _sucursales)
        {
            mapa.Pins.Add(new Pin
            {
                Label = $"Sucursal {sucursal.Nombre}",
                Address = "Ferretería Mi Cobertura",
                Type = PinType.Place,
                Location = sucursal.Ubicacion
            });
        }

        // Esperar a que el control de mapa termine de cargarse antes de pedir permisos y mover la cámara
        mapa.Loaded += OnMapaLoaded;
    }

    private async void OnMapaLoaded(object? sender, EventArgs e)
    {
        if (_mapaInicializado)
            return;

        _mapaInicializado = true;

        try
        {
            // Pedir permiso antes de activar el punto azul en Android
            var permiso = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
            if (permiso != PermissionStatus.Granted)
            {
                permiso = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
            }

            if (permiso == PermissionStatus.Granted)
            {
                mapa.IsShowingUser = true;
            }

            // Pausa breve para asegurar que el mapa ya midió su tamaño en Android
            await Task.Delay(500);
            mapa.MoveToRegion(MapSpan.FromCenterAndRadius(_ubicacionJuticalpa, Distance.FromKilometers(80)));
        }
        catch (Exception ex)
        {
            lblEstado.Text = $"Aviso del mapa: {ex.Message}";
        }
    }

    // Método auxiliar reutilizable para pedir permisos y leer el GPS (Parte II.2 y Parte III.1)
    private async Task<Location?> ObtenerUbicacionGpsAsync()
    {
        try
        {
            // 1. Solicitar permiso de ubicación
            var estadoPermiso = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
            if (estadoPermiso != PermissionStatus.Granted)
            {
                estadoPermiso = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
            }

            if (estadoPermiso != PermissionStatus.Granted)
            {
                lblEstado.Text = "Error: Permiso de ubicación negado.";
                return null;
            }

            // Activar/refrescar el punto azul del usuario una vez concedido el permiso
            mapa.IsShowingUser = true;

            lblEstado.Text = "Leyendo GPS...";

            // 2. Leer GPS con precisión Medium y espera máxima de 10 segundos
            var solicitud = new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(10));
            Location? ubicacion = await Geolocation.Default.GetLocationAsync(solicitud);

            // Caso de error 4: ubicación null
            if (ubicacion == null)
            {
                lblEstado.Text = "Error: No se pudo obtener la ubicación (ubicación nula).";
                return null;
            }

            // Guardar última ubicación y mostrar latitud/longitud con 4 decimales
            _ultimaUbicacion = ubicacion;
            lblEstado.Text = $"Latitud: {ubicacion.Latitude:F4} | Longitud: {ubicacion.Longitude:F4}";
            return ubicacion;
        }
        catch (FeatureNotEnabledException)
        {
            // Caso de error 1: GPS apagado
            lblEstado.Text = "Error: El GPS está apagado. Actívelo e intente de nuevo.";
            return null;
        }
        catch (FeatureNotSupportedException)
        {
            // Caso de error 2: Equipo sin GPS
            lblEstado.Text = "Error: Este equipo no tiene soporte de GPS.";
            return null;
        }
        catch (PermissionException)
        {
            // Caso de error 3: Permiso negado
            lblEstado.Text = "Error: Permiso de ubicación negado.";
            return null;
        }
        catch (Exception ex)
        {
            lblEstado.Text = $"Error al leer el GPS: {ex.Message}";
            return null;
        }
    }

    // Método auxiliar para colocar o reemplazar únicamente el pin "Estoy aquí"
    private void ActualizarPinUsuario(Location ubicacion)
    {
        // Quitar solo el pin anterior del usuario sin borrar los 3 pines de las sucursales
        var pinAnterior = mapa.Pins.FirstOrDefault(p => p.Label == "Estoy aquí");
        if (pinAnterior != null)
        {
            mapa.Pins.Remove(pinAnterior);
        }

        mapa.Pins.Add(new Pin
        {
            Label = "Estoy aquí",
            Address = "Mi ubicación actual",
            Type = PinType.Place,
            Location = ubicacion
        });
    }

    // PARTE II.2: Botón "Mi ubicación"
    private async void OnMiUbicacionClicked(object sender, EventArgs e)
    {
        Location? ubicacion = await ObtenerUbicacionGpsAsync();
        if (ubicacion == null)
            return;

        ActualizarPinUsuario(ubicacion);
        mapa.MoveToRegion(MapSpan.FromCenterAndRadius(ubicacion, Distance.FromKilometers(1)));
    }

    // PARTE II.3: Botones de zoom (Acercar 1 km y Alejar 10 km usando el MISMO método)
    private void OnZoomClicked(object sender, EventArgs e)
    {
        if (sender is Button boton && int.TryParse(boton.CommandParameter?.ToString(), out int kilometros))
        {
            Location centro = _ultimaUbicacion ?? _ubicacionJuticalpa;
            mapa.MoveToRegion(MapSpan.FromCenterAndRadius(centro, Distance.FromKilometers(kilometros)));
        }
    }

    // PARTE III.1 y III.2: Botón "Sucursal más cercana" y tipo de entrega
    private async void OnSucursalMasCercanaClicked(object sender, EventArgs e)
    {
        Location? ubicacion = await ObtenerUbicacionGpsAsync();
        if (ubicacion == null)
            return;

        ActualizarPinUsuario(ubicacion);
        mapa.MoveToRegion(MapSpan.FromCenterAndRadius(ubicacion, Distance.FromKilometers(1)));

        Sucursal? masCercana = null;
        double distanciaMinima = double.MaxValue;

        foreach (var sucursal in _sucursales)
        {
            double distanciaKm = Location.CalculateDistance(
                ubicacion,
                sucursal.Ubicacion,
                DistanceUnits.Kilometers);

            if (distanciaKm < distanciaMinima)
            {
                distanciaMinima = distanciaKm;
                masCercana = sucursal;
            }
        }

        if (masCercana != null)
        {
            lblDistancia.Text = $"Más cercana: {masCercana.Nombre} a {distanciaMinima:F1} km";

            if (distanciaMinima <= 25)
            {
                lblCobertura.Text = "Entrega gratis";
                lblCobertura.BackgroundColor = Color.FromArgb("#DCFCE7");
                lblCobertura.TextColor = Color.FromArgb("#166534");
            }
            else if (distanciaMinima <= 100)
            {
                lblCobertura.Text = "Entrega con costo";
                lblCobertura.BackgroundColor = Color.FromArgb("#FEF3C7");
                lblCobertura.TextColor = Color.FromArgb("#92400E");
            }
            else
            {
                lblCobertura.Text = "Fuera de cobertura";
                lblCobertura.BackgroundColor = Color.FromArgb("#FEE2E2");
                lblCobertura.TextColor = Color.FromArgb("#991B1B");
            }
        }
    }

    /*
     * RESPUESTA A LA PREGUNTA (PARTE III.3):
     * ¿Por qué la distancia de la app no es lo que recorrería un repartidor por la carretera?
     *
     * Porque Location.CalculateDistance calcula la distancia más corta en línea recta entre dos
     * coordenadas sobre la superficie de la Tierra.
     * pero un repartidor en vehículo debe seguir las calles y carreteras reales, las cuales
     * tienen curvas, desvíos, sentidos únicos, puentes, montañas y tráfico, por lo que el recorrido
     * real por carretera casi siempre será mayor que la distancia que muestra la app.
     */
}
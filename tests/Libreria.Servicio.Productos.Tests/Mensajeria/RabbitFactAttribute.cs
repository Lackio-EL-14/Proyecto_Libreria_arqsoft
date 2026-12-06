namespace Libreria.Servicio.Productos.Tests.Mensajeria;

/// <summary>
/// Prueba de integración contra el RabbitMQ real (contenedor <c>rabbitmq</c>). Se omite salvo que
/// <c>RABBITMQ_PRUEBAS=1</c> y estén <c>RabbitMQ__User</c> y <c>RabbitMQ__Password</c> en el entorno.
/// </summary>
public sealed class RabbitFactAttribute : FactAttribute
{
    public RabbitFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("RABBITMQ_PRUEBAS") != "1"
            || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RabbitMQ__User"))
            || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RabbitMQ__Password")))
        {
            Skip = "Defina RABBITMQ_PRUEBAS=1, RabbitMQ__User y RabbitMQ__Password para probar contra RabbitMQ.";
        }
    }
}

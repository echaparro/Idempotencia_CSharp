// Idempotencia: garantiza que una operación produzca el mismo resultado
// aunque se ejecute varias veces. Útil para evitar procesar duplicados
// en pagos, pedidos, etc. cuando hay reintentos o timeouts.
//
// Implementación: el cliente envía un header Idempotency-Key único por operación.
// El servidor almacena el resultado bajo esa clave en primera llamada.
// Llamadas posteriores con la misma clave devuelven el resultado almacenado
// sin ejecutar efectos secundarios.

using System.Collections.Concurrent;
using Microsoft.AspNetCore.Mvc;
using Idempotencia.Models;

namespace Idempotencia.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    // Almacenamiento en memoria de las claves de idempotencia y sus respuestas.
    // ConcurrentDictionary es thread-safe para entornos multi-hilo.
    private static readonly ConcurrentDictionary<string, OrderResponse> _idempotencyStore = new();

    /// <summary>
    /// Crea una orden de forma idempotente.
    /// Si el Idempotency-Key ya fue procesado, devuelve la respuesta anterior sin reprocesar.
    /// </summary>
    /// <param name="request">Datos del producto, cantidad y monto</param>
    /// <param name="idempotencyKey">Header único por operación (UUID recomendado)</param>
    [HttpPost]
    public IActionResult CreateOrder(
        [FromBody] OrderRequest request,
        [FromHeader(Name = "Idempotency-Key")] string idempotencyKey)
    {
        // Validar que el header Idempotency-Key esté presente
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return BadRequest(new { error = "Idempotency-Key header is required" });

        // Paso 1: verificar si esta clave ya fue procesada
        // Si existe, devolvemos la respuesta almacenada sin crear nada nuevo.
        // Esto asegura idempotencia: múltiples llamadas = mismo resultado.
        if (_idempotencyStore.TryGetValue(idempotencyKey, out var existing))
            return Ok(new { message = "Idempotent response (already processed)", order = existing });

        // Paso 2: procesar la operación real (crear la orden)
        var order = new OrderResponse
        {
            OrderId = Guid.NewGuid(),
            Status = "Processed",
            Product = request.Product,
            Quantity = request.Quantity,
            Amount = request.Amount,
            CreatedAt = DateTime.UtcNow
        };

        // Paso 3: almacenar el resultado asociado a la clave de idempotencia
        // TryAdd asegura que solo se guarde una vez incluso en concurrencia
        _idempotencyStore.TryAdd(idempotencyKey, order);

        return Ok(new { message = "Order created", order });
    }

    /// <summary>
    /// Lista todas las claves de idempotencia procesadas (solo para demo/verificación).
    /// </summary>
    [HttpGet]
    public IActionResult GetProcessedOrders()
    {
        return Ok(_idempotencyStore.Select(kv => new { IdempotencyKey = kv.Key, Order = kv.Value }));
    }
}

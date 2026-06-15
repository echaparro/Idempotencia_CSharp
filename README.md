# Idempotencia en C#

API REST con soporte de idempotencia mediante `Idempotency-Key`.

## ¿Qué es la idempotencia?

Una operación es **idempotente** si ejecutarla una o varias veces produce el **mismo resultado** y **los mismos efectos secundarios**.

### Caso de uso típico

Imagina un cliente que hace un pago, pero la conexión se cae antes de recibir la respuesta. El cliente reintenta la misma petición. Sin idempotencia, el servidor procesaría el pago dos veces. Con idempotencia, el servidor detecta el reintento y devuelve el resultado anterior sin cobrar de nuevo.

## ¿Cómo se implementa?

1. El cliente genera un **UUID único** por operación y lo envía en el header `Idempotency-Key`.
2. El servidor recibe la petición y **busca la clave** en su almacenamiento (memoria, Redis, BD):
   - Si **no existe**: procesa la operación, guarda el resultado asociado a la clave y lo devuelve.
   - Si **existe**: devuelve el resultado guardado sin ejecutar la operación.
3. El almacenamiento debe tener una política de expiración (TTL) para liberar memoria.

### Diagrama

```
Cliente                          Servidor
   |                                |
   |-- POST /api/orders ----------->|  Primera vez
   |   Idempotency-Key: uuid-123    |  Procesa y guarda
   |<-- 200 Order created ----------|
   |                                |
   |-- POST /api/orders ----------->|  Reintento (timeout)
   |   Idempotency-Key: uuid-123    |  Detecta clave repetida
   |<-- 200 (cached) ---------------|  Devuelve respuesta guardada
```

## Endpoints

### POST /api/orders

Crea una orden de forma idempotente.

```
POST /api/orders
Idempotency-Key: 7a1b2c3d-4e5f-6a7b-8c9d-0e1f2a3b4c5d

{
  "product": "Laptop",
  "quantity": 1,
  "amount": 1500.00
}
```

Respuestas:
- **200** → Orden creada (primera vez) o respuesta en caché (reintento).
- **400** → Falta el header `Idempotency-Key`.

### GET /api/orders

Lista las órdenes procesadas (útil para verificar el estado del almacenamiento).

## Tecnologías

- **.NET 10** — Framework
- **Swashbuckle 10** — Documentación Swagger/OpenAPI
- **ConcurrentDictionary** — Almacenamiento en memoria thread-safe

## Almacenamiento en producción

En este ejemplo usamos un `ConcurrentDictionary<string, OrderResponse>` estático en memoria. Esto es útil para demostrar el concepto, pero **no es apto para producción** por tres razones:

| Problema | Explicación |
|---|---|
| **No persiste** | Al reiniciar la aplicación se pierden todas las claves, permitiendo reprocesar operaciones previas. |
| **No se comparte** | Si escalas horizontalmente (varias instancias del API), cada instancia tiene su propio diccionario, por lo que un reintento podría caer en una instancia distinta y procesar duplicados. |
| **No expira** | Las claves se acumulan indefinidamente, provocando un memory leak. |

### Soluciones recomendadas

| Almacenamiento | TTL | Distribuido | Ejemplo de uso |
|---|---|---|---|
| **Redis** | `EXPIRE` | Sí | El estándar en la industria. Rápido, con expiración automática. Lo usan Stripe y PayPal. |
| **PostgreSQL / SQL Server** | Columna `CreatedAt` + cleanup | Sí (read replicas) | Útil si ya usas el mismo RDBMS y quieres evitar otra dependencia. |
| **MongoDB** | TTL Index | Sí | Alternativa NoSQL con expiración nativa. |

### Ejemplo con Redis + IDistributedCache

```csharp
public class OrderService
{
    private readonly IDistributedCache _cache;

    public OrderService(IDistributedCache cache) => _cache = cache;

    public async Task<OrderResponse> CreateOrderAsync(OrderRequest request, string idempotencyKey)
    {
        var cached = await _cache.GetStringAsync(idempotencyKey);
        if (cached is not null)
            return JsonSerializer.Deserialize<OrderResponse>(cached);

        var order = new OrderResponse
        {
            OrderId = Guid.NewGuid(),
            Product = request.Product,
            Quantity = request.Quantity,
            Amount = request.Amount,
            CreatedAt = DateTime.UtcNow,
            Status = "Processed"
        };

        await _cache.SetStringAsync(
            idempotencyKey,
            JsonSerializer.Serialize(order),
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24)
            });

        return order;
    }
}
```

Para usar Redis solo necesitas agregar en `Program.cs`:
```csharp
builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = builder.Configuration.GetConnectionString("Redis");
});
```

Otros servicios como **Azure Cache for Redis**, **AWS ElastiCache** o **Cloudflare KV** también funcionan con el mismo patrón.

## Ejecutar

```bash
dotnet run --project Idempotencia/Idempotencia
```

Luego abre `http://localhost:5064/swagger` para probar los endpoints.

using System.Security.Claims;
using System.Text.Json;
using Calibra.Api.Data;
using Calibra.Api.Domain;

namespace Calibra.Api.Services;

/// <summary>
/// Adaugă evenimente în jurnalul de audit. Evenimentul se salvează în același
/// SaveChanges cu modificarea pe care o descrie.
/// </summary>
public class AuditService
{
    private readonly AppDbContext _db;
    private readonly IHttpContextAccessor _http;

    public AuditService(AppDbContext db, IHttpContextAccessor http)
    {
        _db = db;
        _http = http;
    }

    public Guid? CurrentUserId()
    {
        var id = _http.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(id, out var g) ? g : null;
    }

    public void Add(string objectType, string objectId, string action, object? before = null, object? after = null,
        bool system = false)
    {
        _db.AuditEvents.Add(new AuditEvent
        {
            ActorId = system ? null : CurrentUserId(),
            ObjectType = objectType,
            ObjectId = objectId,
            Action = action,
            BeforeJson = before is null ? null : JsonSerializer.Serialize(before),
            AfterJson = after is null ? null : JsonSerializer.Serialize(after),
            OccurredAt = DateTime.UtcNow,
        });
    }
}

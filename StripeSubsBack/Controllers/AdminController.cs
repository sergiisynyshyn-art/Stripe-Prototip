using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;

namespace StripeSubsDemo.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AdminController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ILogger<AdminController> _logger;
    private readonly IWebHostEnvironment _env;

    public AdminController(AppDbContext db, ILogger<AdminController> logger, IWebHostEnvironment env)
    {
        _db = db;
        _logger = logger;
        _env = env;
    }

    /// <summary>
    /// ⚠️ SOLO PARA DESARROLLO: Limpia todas las tablas de la base de datos
    /// </summary>
    [HttpPost("reset-database")]
    public async Task<IActionResult> ResetDatabase()
    {
        if (!_env.IsDevelopment())
        {
            return BadRequest("Reset database solo disponible en Development");
        }

        try
        {
            _logger.LogWarning("⚠️ RESETEANDO BASE DE DATOS...");

            // Limpiar en orden de dependencias (evitar violaciones FK)
            await _db.PaymentRecords.ExecuteDeleteAsync();
            _logger.LogInformation("✓ PaymentRecords eliminados");

            await _db.Subscriptions.ExecuteDeleteAsync();
            _logger.LogInformation("✓ Subscriptions eliminados");

            await _db.Prices.ExecuteDeleteAsync();
            _logger.LogInformation("✓ Prices eliminados");

            await _db.CustomerMaps.ExecuteDeleteAsync();
            _logger.LogInformation("✓ CustomerMaps eliminados");

            await _db.Users.ExecuteDeleteAsync();
            _logger.LogInformation("✓ Users eliminados");

            await _db.SaveChangesAsync();

            return Ok(new { message = "Base de datos limpiada exitosamente", timestamp = DateTime.UtcNow });
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error al resetear DB: {ex.Message}");
            return StatusCode(500, new { error = ex.Message });
        }
    }
}

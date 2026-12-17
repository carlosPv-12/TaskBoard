using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TaskBoard.Api.Data;

namespace TaskBoard.Api.Services.Brain;

/// <summary>El cerebro es de una sola persona: el resto de cuentas no lo ve.</summary>
public class BrainAccess(AppDbContext context, IOptions<BrainOptions> options)
{
    public async Task<bool> AllowedAsync(int userId)
    {
        if (!options.Value.Configured) return false;
        var email = await context.Users.Where(u => u.Id == userId).Select(u => u.Email).FirstOrDefaultAsync();
        return string.Equals(email, options.Value.OwnerEmail?.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}

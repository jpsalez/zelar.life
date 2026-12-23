using Microsoft.EntityFrameworkCore;

namespace Zelar.Api.Data;

public class ZelarDbContext(DbContextOptions<ZelarDbContext> options) : DbContext(options);

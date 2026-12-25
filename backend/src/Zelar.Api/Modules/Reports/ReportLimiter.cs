using Zelar.Api.Modules.Assistant;

namespace Zelar.Api.Modules.Reports;

/// <summary>Um relatório é uma consulta pesada.</summary>
public class ReportLimiter(TimeProvider clock) : CallLimiter(
    clock, 20, TimeSpan.FromMinutes(10), "Muitos relatórios seguidos. Tente de novo em alguns minutos.");

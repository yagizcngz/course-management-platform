using EdTechApi.Core.DTOs;

namespace EdTechApi.Business.Interfaces
{
    public interface IReportService
    {
        Task<ReportSummary> GetSummaryAsync(DateTime now, TimeZoneInfo zone);
    }
}

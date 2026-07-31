#nullable enable
namespace SaaSForge.Application.Common.Interfaces;

public interface IEmailTemplateService
{
    Task<(string Subject, string HtmlBody, string PlainText)> RenderAsync(
        string templateName,
        Dictionary<string, string> variables,
        CancellationToken ct = default);
}

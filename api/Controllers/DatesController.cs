using System.Globalization;
using System.Text;
using System.Xml;
using Amazon.DynamoDBv2;
using MessageApi.Models;
using MessageApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace MessageApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class DatesController(IDateStore store) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<EventDate>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<EventDate>>> GetAll(CancellationToken cancellationToken)
    {
        try
        {
            var dates = await store.GetAllAsync(cancellationToken);
            return Ok(dates);
        }
        catch (AmazonDynamoDBException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                detail = "The dates database is unavailable.",
                error = exception.ErrorCode
            });
        }
    }

    [HttpGet("rss")]
    [HttpGet("/rss.xml")]
    [Produces("application/rss+xml")]
    public async Task<IActionResult> Rss(CancellationToken cancellationToken)
    {
        IReadOnlyList<EventDate> dates;
        try
        {
            dates = await store.GetAllAsync(cancellationToken);
        }
        catch (AmazonDynamoDBException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                detail = "The dates database is unavailable.",
                error = exception.ErrorCode
            });
        }

        var now = DateTimeOffset.Now;
        var rssDates = dates
            .OrderByDescending(item => item.Date)
            .Take(10)
            .ToArray();

        var rss = new StringBuilder();
        rss.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\" ?>");
        rss.AppendLine("<rss version=\"2.0\">");
        rss.AppendLine("<channel>");
        rss.AppendLine("  <title>3rd Space</title>");
        rss.AppendLine("  <link>https://3rdspace.surf</link>");
        rss.AppendLine("  <description>Dates of our 3rd Space events</description>");

        foreach (var item in rssDates)
        {
            var title = item.Date.ToString("dddd d MMMM", CultureInfo.InvariantCulture);
            var description = new[] { item.Time, item.Location, item.Description }
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value.Trim())
                .Distinct(StringComparer.Ordinal)
                .Aggregate((left, right) => $"{left}, {right}");

            rss.AppendLine("  <item>");
            rss.AppendLine($"    <title>{XmlEscape(title)}</title>");
            rss.AppendLine($"    <description>{XmlEscape(description)}</description>");
            rss.AppendLine($"    <pubDate>{item.Date.ToUniversalTime().ToString("R", CultureInfo.InvariantCulture)}</pubDate>");
            rss.AppendLine($"    <guid isPermaLink=\"false\">{XmlEscape(item.Id)}</guid>");
            rss.AppendLine("  </item>");
        }

        rss.AppendLine("</channel>");
        rss.AppendLine("</rss>");
        return Content(rss.ToString(), "application/rss+xml", Encoding.UTF8);
    }

    private static string XmlEscape(string value) => XmlEncoder.Encode(value);

    private static class XmlEncoder
    {
        public static string Encode(string value)
        {
            var settings = new XmlWriterSettings
            {
                OmitXmlDeclaration = true,
                ConformanceLevel = ConformanceLevel.Fragment
            };

            using var output = new StringWriter(CultureInfo.InvariantCulture);
            using (var writer = XmlWriter.Create(output, settings))
            {
                writer.WriteString(value);
            }
            return output.ToString();
        }
    }
}

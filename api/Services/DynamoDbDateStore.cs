using Amazon;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using MessageApi.Models;

namespace MessageApi.Services;

public sealed class DynamoDbDateStore : IDateStore
{
    private readonly IAmazonDynamoDB _client;
    private readonly string _tableName;

    public DynamoDbDateStore()
    {
        var tableArn = Environment.GetEnvironmentVariable("DATES_TABLE_ARN")
            ?? "arn:aws:dynamodb:ap-southeast-2:189324273358:table/dates";
        var arnParts = tableArn.Split(':', StringSplitOptions.None);
        var region = arnParts.Length > 3 ? arnParts[3] : Environment.GetEnvironmentVariable("AWS_REGION") ?? "ap-southeast-2";
        var resource = arnParts.Length > 5 ? arnParts[^1] : "table/dates";
        var tableName = Environment.GetEnvironmentVariable("DATES_TABLE_NAME")
            ?? (resource.StartsWith("table/", StringComparison.Ordinal) ? resource[6..] : resource);

        _client = new AmazonDynamoDBClient(RegionEndpoint.GetBySystemName(region));
        _tableName = tableName;
    }

    public async Task<IReadOnlyList<EventDate>> GetAllAsync(CancellationToken cancellationToken)
    {
        var dates = new List<EventDate>();
        Dictionary<string, AttributeValue>? exclusiveStartKey = null;

        do
        {
            var response = await _client.ScanAsync(new ScanRequest
            {
                TableName = _tableName,
                ExclusiveStartKey = exclusiveStartKey
            }, cancellationToken);

            foreach (var item in response.Items ?? [])
            {
                var id = GetString(item, "id");
                var dateText = GetString(item, "date");
                if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(dateText)) continue;

                if (!TryParseDate(dateText, out var date)) continue;

                dates.Add(new EventDate(
                    id,
                    date,
                    GetString(item, "description") ?? string.Empty,
                    GetString(item, "location") ?? string.Empty,
                    GetString(item, "time") ?? string.Empty));
            }

            exclusiveStartKey = response.LastEvaluatedKey is { Count: > 0 }
                ? response.LastEvaluatedKey
                : null;
        }
        while (exclusiveStartKey is not null);

        return dates
            .OrderBy(item => item.Date)
            .ToArray();
    }

    private static string? GetString(IReadOnlyDictionary<string, AttributeValue> item, string name)
    {
        return item.TryGetValue(name, out var value) ? value.S : null;
    }

    private static bool TryParseDate(string value, out DateTimeOffset date)
    {
        if (DateTime.TryParseExact(value.Trim(), "d/M/yyyy", null,
                System.Globalization.DateTimeStyles.AllowWhiteSpaces,
                out var parsed))
        {
            date = new DateTimeOffset(parsed, TimeSpan.FromHours(12));
            return true;
        }
        if (DateTime.TryParseExact(value.Trim(), "dd/MM/yyyy", null,
                System.Globalization.DateTimeStyles.AllowWhiteSpaces,
                out parsed))
        {
            date = new DateTimeOffset(parsed, TimeSpan.FromHours(12));
            return true;
        }
        return DateTimeOffset.TryParse(value, out date);
    }
}

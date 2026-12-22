using System.Text.Json;
using System.Text.Json.Serialization;
using TaskItemStatus = TaskTracker.Core.Enums.TaskStatus;

namespace TaskTracker.Api.Contracts;

public sealed class TaskStatusInputConverter : JsonConverter<TaskItemStatus>
{
    public override TaskItemStatus Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException("Task status must be a string.");
        }

        return reader.GetString()?.ToLowerInvariant() switch
        {
            "todo" => TaskItemStatus.ToDo,
            "inprogress" => TaskItemStatus.InProgress,
            "review" or "inreview" => TaskItemStatus.InReview,
            "done" => TaskItemStatus.Done,
            _ => throw new JsonException("Task status is not supported.")
        };
    }

    public override void Write(
        Utf8JsonWriter writer,
        TaskItemStatus value,
        JsonSerializerOptions options)
    {
        if (!Enum.IsDefined(value))
        {
            throw new JsonException("Task status is not supported.");
        }

        writer.WriteStringValue(value.ToString());
    }
}

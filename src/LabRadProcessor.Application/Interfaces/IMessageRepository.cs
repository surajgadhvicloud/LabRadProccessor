using LabRadProcessor.Domain;

namespace LabRadProcessor.Application.Interfaces;

public interface IMessageRepository
{
    /// <summary>
    /// Returns true if an item with this idempotency key already exists in DynamoDB
    /// with a terminal status (Persisted or DuplicateIgnored).
    /// </summary>
    Task<bool> IsAlreadyProcessedAsync(string idempotencyKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves or overwrites the full Hl7Message item in DynamoDB.
    /// Uses PutItem — idempotent for final saves.
    /// </summary>
    Task SaveAsync(Hl7Message message, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates only the Status and CurrentStage fields of an existing item.
    /// Used to transition state (e.g., to Processing) before expensive operations.
    /// </summary>
    Task UpdateStatusAsync(string messageId, ProcessingStatus status, string stage, CancellationToken cancellationToken = default);
}

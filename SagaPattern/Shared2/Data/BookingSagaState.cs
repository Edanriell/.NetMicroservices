using MassTransit;

namespace Shared.Data;

public class BookingSagaState : SagaStateMachineInstance
{
    // Additional saga data
    public Guid AppointmentId { get; set; }
    public string CurrentState { get; set; } = "None";
    public Guid CorrelationId { get; set; } // For correlating messages

    // You can add more fields (e.g., Payment-related).
}
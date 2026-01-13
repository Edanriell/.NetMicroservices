using Microsoft.EntityFrameworkCore;

namespace AppointmentsApi.Models;

// Important !

// Aggregates and aggregate roots
// Let us take our appointment booking service and the related aggregate. An invariant would be a
// rule around dates, where an appointment cannot be scheduled in the past. This can be enforced
// by rejecting scheduling requests where the start time is less than the current time. A good way of
// determining an aggregate root is to consider whether deleting a record should trigger a cascade
// deletion of other objects in the hierarchy. Our aggregate root represents a cluster of associated
// objects treated as a unit for data-related changes. 

// In our healthcare management system, the appointment scheduling service and functionality
// can be effectively modeled using the aggregate pattern, since an aggregate encapsulates related
// entities and value objects, ensuring consistency and enforcing business rules within its boundary.

// The Appointment aggregate can be designed to include the following:
// Aggregate root: Appointment entity, identified by a unique AppointmentId
// Entities:
// Patient: Represents the individual receiving care
// Doctor: Represents the healthcare provider
// Value objects:
// TimeSlot: Encapsulates the start and end times of the appointment
// Location: Specifies where the appointment will take place

// By modeling the appointment scheduling system as an aggregate, we create a robust structure
// that aligns with DDD principles, facilitating maintainability and scalability in the healthcare
// management system. Some of the benefits of this modeling include the following:

// Consistency enforcement: By encapsulating related entities and value objects, the
// aggregate ensures that all business rules and invariants are maintained within its boundary

// Simplified data access: External components interact with the aggregate root
// (Appointment), reducing the complexity of data access and manipulation

// Transaction management: Operations that modify the aggregate’s state are handled as
// a single transaction, ensuring atomicity and consistency

// ----------------------------------------------------------------

// Important !

// An Aggregate is a cluster of domain objects (entities + value objects) that belong together.
// A consistency boundary inside a single bounded context
// It answers this question: “Which objects must always be consistent together in the same transaction?”

// An Aggregate Root is the main entity through which related objects are accessed.
// The only object outside code is allowed to hold a reference to
// Its responsibilities:
// Enforce invariants (business rules that must always be true)
// Control modifications of internal entities
// Define the transactional boundary

// ----------------------------------------------------------------

// Important !

// DDD’s first rule is: Behavior belongs on the domain model
// So if everything could live on entities/aggregates, services wouldn’t be needed.
// Services exist only when behavior:
// does not naturally belong to a single entity/value object, and
// still represents a meaningful domain or application action

// There is 3 types of services.
// Domain Services (Domain Layer)
// Application Services (Application Layer)
// Infrastructure Services (Infrastructure Layer)

// Domain Services (Domain Layer)
// Problem they solve:
// Some business logic spans multiple aggregates or concepts and doesn’t belong to any single entity.
// Characteristics
// Contain business rules
// Speak in ubiquitous language
// Are stateless
// Live in the Domain layer
// Operate on domain objects, not DTOs
// Have no infrastructure concerns
// Example
// “Can this customer place this order?”
// That logic doesn’t belong only to Customer or only to Order.
// public class OrderEligibilityService
// {
//     public bool CanPlaceOrder(Customer customer, Order order)
//     {
//         return customer.IsActive && order.TotalAmount <= customer.CreditLimit;
//     }
// }
// If you feel tempted to create a domain service:
// Ask: “Which entity would feel weird owning this?”
// If the answer is “all of them” → domain service

// Application Services (Application Layer)
// Problem they solve:
// They coordinate a use case.
// They answer:
// “What happens when the user does X?”
// Characteristics
// Orchestrate use cases
// Control transactions
// Call repositories
// Call domain services
// Publish domain events
// Do NOT contain business rule
// Think of them as workflow coordinators.
// Example
// public class PlaceOrderHandler
// {
//     public async Task Handle(PlaceOrderCommand command)
//     {
//         var customer = await _customerRepo.Get(command.CustomerId);
//         var order = Order.Create(customer.Id);
//
//         order.AddProduct(command.ProductId, command.Quantity);
//
//         if (!_eligibilityService.CanPlaceOrder(customer, order))
//             throw new BusinessRuleViolation();
//
//         await _orderRepo.Save(order);
//     }
// }
// MediatR handlers
// REPR CreateOne, UpdateOne
//     → these are Application Services, even if they’re not named that way.

// Infrastructure Services (Infrastructure Layer)
// Problem they solve:
// Interaction with the outside world.
// Examples:
// Email sending
// File storage
// Clock / DateTime
// Payment gateways
// Message buses
// External APIs
// Characteristics
// Contain technical logic
// Implement interfaces defined elsewhere
// Are replaceable
// Have zero domain knowledge
// Example
// public class SmtpEmailSender : IEmailSender
// {
//     public Task SendAsync(Email email) { ... }
// }
// The domain never depends on this—only on the interface.

// Quick decision table 
// Question	Put it in
// Is it a business rule?	Entity or Domain Service
// Does it span multiple aggregates?	Domain Service
// Is it a use case?	Application Service
// Is it IO / technical?	Infrastructure Service
// Does it mutate domain state?	Aggregate Root only

// ----------------------------------------------------------------

// Value objects have their place in the domain
// model as they are used to measure and quantify parts of the domain. 
// They do not boast identity keys in the same way that entities do, but their keys are formed through
// the composition of the values of all their properties, hence the name value objects. 

// Given that the data they store is so important in defining their identity and uniqueness in our system,
// these objects are immutable; that is, they never change once they are created. Understanding the
// differences between entity models and value objects is essential.

// Remember that the value object’s values should never change once an object has been created.
// Instead, another instance should be created with the new intended values when necessary. We
// can do so if these objects must be compared by comparing all the values. This gets easier and more
// practical since the introduction of record types in C# 10. Records differ from classes and structs
// in that record types are based on value-based equality for comparisons. Two record objects are
// considered equal if the record definitions are identical and the values in both records are equal
// for every field.

// Value objects can have methods and behaviors, but their scope should be limited. Methods should
// only compute and never change the state of the value object or values therein, noting that it is
// immutable. Remember, we should create a new object if new values are required. 

// When scoping value objects for your system, assessing all the information needed from the
// start is essential to making this value object airtight. An excellent example of making sure the
// information is correct is weight. It is easy to store data on a patient and state that they weigh 50.
// But the value 50 by itself is useless, considering how many possible units of measurement there
// are. So, in practicality, this value has no meaning without the unit. 50 lbs. (pounds) is an entirely
// different measurement from 50 kg. We also need to ensure that the Class or Record type used
// to store this information restricts which value can be updated at a time. For instance, changing
// the numeric value is acceptable as a person may have gained or lost weight. However, allowing
// the same flexibility to update the unit by itself can have a more profound impact on what the
// numeric value means regarding the weight change. It’s better to design the type so that the unit
// can only be changed together with the numeric weight value, never on its own.

/// <summary>
///     Value Object representing a time slot for an appointment
/// </summary>
[Owned]
public record TimeSlot
{
    public TimeSlot(DateTime start, DateTime end)
    {
        if (end <= start) throw new ArgumentException("End time must be after start time.");

        Start = start;
        End = end;
    }

    public DateTime Start { get; init; }
    public DateTime End { get; init; }

    public TimeSpan Duration => End - Start;
}

// The TimeSlot record encapsulates the start and end times of an appointment. Using a record, we
// benefit from value-based equality and immutability, simplifying equality checks and ensuring
// that the time slot remains consistent once created. 

// The most crucial goal here, once again, is to ensure that the state of the value object is not changed
// after it is created. So whether you choose to use a Record or Class type, the values should be set
// through the constructor at the time of object creation, and the constructor must also perform
// all validation and invariant checks. 

// It is also good practice to define the value objects as read-only types to guard against modifications
// beyond that. Remember, though, that with a class type, you must include appropriate logic for
// equality comparison. In contrast, a record type comes with that built in since it is based on valuebased equality semantics.

/// <summary>
///     Value Object representing the location of an appointment
/// </summary>
[Owned]
public record Location(string RoomNumber, string Building);

/// <summary>
///     Aggregate Root: Appointment
///     Represents a scheduled medical appointment with business rules and domain logic
/// </summary>
public class Appointment
{
    // EF Core constructor
    private Appointment()
    {
    }

    public Appointment(Guid appointmentId, Guid patientId, Guid doctorId, TimeSlot slot, Location location,
        string purpose
        // DateTime? dateTimeConfirmed = null
    )
    {
        AppointmentId = appointmentId;
        PatientId = patientId;
        DoctorId = doctorId;
        Slot = slot;
        Location = location;
        Purpose = purpose;
        // DateTimeConfirmed = dateTimeConfirmed;
    }

    public Guid AppointmentId { get; private set; }
    public Guid PatientId { get; private set; }
    public Guid DoctorId { get; private set; }
    public TimeSlot Slot { get; private set; } = null!;
    public Location Location { get; private set; } = null!;

    public string Purpose { get; private set; } = string.Empty;
    // public DateTime? DateTimeConfirmed { get; private set; }

    // At a minimum, we need to ensure that we use constructors to enforce object creation rules. We list
    // the required values and assign them upon creation. It is common practice to include validation
    // checks and/or default values at this stage

    /// <summary>
    ///     Domain behavior: Reschedule the appointment to a new time slot
    /// </summary>
    public void Reschedule(TimeSlot newSlot)
    {
        // Business rules to check for conflicts, etc.
        Slot = newSlot;
    }

    /// <summary>
    ///     Domain behavior: Change the purpose of the appointment
    /// </summary>
    public void ChangePurpose(string newPurpose)
    {
        Purpose = newPurpose;
    }

    // We also have some examples of behaviors that we implement in the method. Traditionally, you
    // want to implement these in the business logic layer or a repository. For a rich data model, we
    // equip it with the methods it needs to morph its data as needed. We may also implement our own
    // validation rules in these methods. 
    // public void Confirm(DateTime dateConfirmed)
    // {
    //     if (DateTimeConfirmed.HasValue) return;
    //
    //     DateTimeConfirmed = dateConfirmed;
    // }
}

// Relationships in aggregates
// Since aggregates are clusters of related objects, we need to fully understand how those objects
// relate to one another. We think of relationships as bi-directional; Object A relates to Object B, and
// vice versa. 

// For example, a patient has an appointment, and we need to schedule an appointment for a patient.
// This way of thinking might contradict the principles of DDD, though, because we are trying to reduce
// couplings, and a two-way relationship can introduce unnecessary complexity and tight coupling.
// While Appointment might reference Patient by ID, Patient does not need a direct reference to
// Appointment. This approach keeps aggregates self-contained and simplifies their interactions.

// In DDD, we want to promote the notion that one-way relationships will suffice. If we go for
// two-way relationships, which might seem plausible, we must ensure that the added complexity
// is justifiable. A relationship allows one object to access details related to the other. This means
// that we should be able to see all the details of the related appointment from the patient, but we
// do not need to see all the patient’s details when going in the other direction. 

// A simple ID reference to the patient can suffice. If we introduce a bi-directional relationship, we
// create a direct dependency between appointments and patients, which isn’t necessarily true. A good
// measure to use in defining our models is to ask, “Can I define this object without needing the other?”

// An excellent guideline is to consider whether our aggregates should always flow in a single
// direction from the root to its dependents and never the other way around.

// Handling relationships that span aggregates
// Handling relationships spanning DDD aggregates requires strategies that preserve each aggregate’s
// autonomy and integrity. Systems can maintain robustness and scalability by referencing other
// aggregates by identity, utilizing domain events, coordinating through application services, 
// and embracing eventual consistency. Eventual consistency is a strategy for maintaining data
// consistency across bounded contexts or services without requiring immediate synchronization.
// This technique allows us to avoid enforcing strict, real-time consistency across the entire system,
// which can lead to tight coupling and performance bottlenecks, and instead, different parts of the
// system can be updated asynchronously, typically using domain events. We will discuss this in
// more detail in Anchor 3, Applying Event-Sourcing Patterns.

// We know that aggregates are boundaries between logical groupings in our applications. We
// enforce these boundaries by restricting direct references to objects in the aggregate if they are
// not the root. In our example of the patient and the address, we can safely make the patient record
// reference the address, making our address an entity or value object. 

// The critical thing to note in this association is that the only way to get the correct address for
// a patient is by traversing the patient’s record. The address won’t be referenced anywhere else.
// However, patients can be referenced from other aggregates, such as an appointment record or a
// document. So, it is essential to understand when a bit of data can be referenced directly, and we
// can use this to guide our core domain concepts.
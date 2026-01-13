using System.Reflection;
using AppointmentsApi.Data;
using AppointmentsApi.Services;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Notification.Service;

var builder = WebApplication.CreateBuilder(args);
// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddDbContext<AppointmentContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddDbContext<EventStoreDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("EventStoreDatabase")));

// Register PatientsApiClient
builder.Services.AddHttpClient<PatientsApiClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["ApiEndpoints:PatientsApi"]);
});

// Register DoctorsApiClient
builder.Services.AddHttpClient<DoctorsApiClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["ApiEndpoints:DoctorsApi"]);
});

// Other service configurations
builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<AppointmentCreatedConsumer>();
    x.UsingRabbitMq((context, cfg) =>
    {
        // Configure the receive endpoint
        cfg.ReceiveEndpoint("appointment_created_queue", e =>
        {
            e.PrefetchCount = 1; // Fetch one message at a time
            e.UseConcurrencyLimit(1); // Process one message at a time
            e.ConfigureConsumer<AppointmentCreatedConsumer>(context);
        });
    });
});
// Other service configurations

builder.Services.AddTransient<IEmailService, EmailService>();
builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly()));
var app = builder.Build();
// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment()) app.UseDeveloperExceptionPage();
app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();

// microservices application is best implemented using the Database-Per-Service pattern. The major drawback to this pattern choice is that we cannot guarantee
// that our databases will always remain in sync if one of the operations fails.

// Choreography is a method of coordinating sagas where participating services use messages or
// events to notify each other of completion or failure. In this model, the event broker sits between
// the services but does not control the flow of messages or the flow of the saga. This means there
// is no central point of reference or control, and each service monitors a message that serves as a
// confirmation trigger for it to initiate its operation.

// In a choreography saga, each participant is autonomous, reacting only to the domain events it
// subscribes to and, when its local transaction succeeds or fails, emits a new event that will be observed by whichever service needs the result. For that relay to remain reliable, every event must
// serve two distinct purposes:
// It must supply just enough business data for the next service to do its work
// It must carry a correlation identifier that lets every message in the chain be stitched back
// to the single business request that spawned the saga
// Getting these two concerns right is the difference between an elegant, observable workflow and
// a brittle, tightly coupled mess of messages. If an event contains more data than the immediate
// recipient needs, some problems surface:
// The payload becomes larger than necessary, increasing network bandwidth and deserialization costs
// It leaks implementation details that entice other teams to depend on fields that were
// never intended for them
// When another service later decides to alter its internal model (for example, renaming a field
// or adding a new optional value), dozens of downstream consumers can break unexpectedly
// By restricting the payload to the subset of facts the next hop truly uses, you uphold the boundary
// between microservices and slow the ripple effect of change.
// Conversely, suppose the event supplies less than required. In that case, the recipient will need to
// call another service or query another data store to fetch the missing context, turning an otherwise
// asynchronous flow into a chatty, synchronous one.
// A choreography saga also needs to know which messages belong together. A single user action
// may spawn dozens of events, retries, and compensations over minutes or hours. By assigning a
// correlation ID (often called SagaId, CorrelationId, or TraceId) now the saga begins and including that token in every subsequent event, you create a breadcrumb trail that tracing systems, log
// aggregators, and human debuggers can follow end to end.
// Correlation IDs serve three practical purposes:
// Tracing and observability: Distributed-tracing middleware (e.g., OpenTelemetry) can
// visualize the entire saga as a single span containing child spans for each service, making
// it obvious where latency or failures originate
// Idempotency and deduplication: A consumer can keep a lightweight record of messages
// it has processed for a given ID. If the same event is delivered twice (because the producer
// retried), the consumer discards the duplicate without corrupting its local state.
// Business auditability: Product owners and compliance auditors often need to answer
// what exactly happened to payment #123. Storing the correlation ID with each database
// change and message log enables the reconstruction of the entire narrative.
// The main takeaway from the choreography model is that there is no central point of control. Each
// service will monitor events and determine whether to act. The message’s contents will inform the
// service what it should do, and if it acts, it will reply with a message stating the success or failure of its
// action. If the last service of the saga is successful, then no message is produced and the saga will end.
// A well-behaved saga transforms a multi-step workflow (such as registering a patient, charging
// a fee, booking an appointment, and saving documents) into a sequence of autonomous but coordinated local transactions. If we were to visualize this process using our user registration and
// appointment booking example mentioned earlier in this chapter, we would have a flow like this:
// 1. The user submits a registration and appointment booking request (client request).
// 2. The registration service stores the new user’s data and then publishes an event with
// relevant appointment and payment details. This event could be referred to, for example,
// as USER_CREATED.
// 3. The payment service listens for USER_CREATED events and attempts to process a payment
// as necessary. When successful, it produces a PAYMENT_SUCCESS event.
// 4. The appointment booking service processes PAYMENT_SUCCESS events and proceeds to add
// the appointment information as expected. This service makes the booking arrangements
// and produces a BOOKING_SUCCESS event for the next service.
// 5. The document upload service receives the BOOKING_SUCCESS event and proceeds to upload
// the documents and add a record to the document service data store.
// This example shows that we can track the processes along the chain. If we wanted to know the
// details of each leg and the outcome, we could have the registration service listen to all events and
// create state updates or logs of the progress along the saga. It will also be able to communicate
// the success or failure of the saga back to the client.
// What happens, though, when a service fails? How do we mitigate or reap the benefit of the saga’s
// ability to reverse changes that have already occurred? Let’s review that next.
// Rollback on failure
// Sagas are necessary because they allow us to roll back the changes that have already happened
// when something fails. The service will publish an event stating that a local transaction failed. We
// need additional code in the preceding service to react with the rollback procedures accordingly.
// For example, if our payment service operation failed, the flow would look like this:
// 1. The appointment booking service failed to confirm the booking and published a BOOKING_
// FAILED event.
// 2. The payment service receives the BOOKING_FAILED event and proceeds to issue a refund
// to the client. This would be a remediation step.
// 3. The preceding registration service will see the BOOKING_FAILED event and notify the client
// that the booking was unsuccessful.
//     
// In this situation, we are not entirely reversing every step since we retain the user’s registration
// information for future reference. What is essential, though, is that the next service in the saga,
// which uploads the documents, is not configured to listen for the BOOKING_FAILED event. Therefore,
// it will have no effect unless it receives a BOOKING_SUCCESS event.
//
// A choreography saga succeeds only when every participant publishes its success or failure event
// in a timely fashion. The most insidious fault, therefore, is not an explicit BOOKING_FAILED event
// but the absence of the BOOKING_SUCCESS or BOOKING_FAILED message altogether. This can occur if
// the appointment booking service commits its local database transaction and then crashes before
// emitting the event, or if its message broker connection stalls while the process remains active.
// Because no single component manages the end-to-end process, other services wait, uncertain
// whether the booking is still in progress, has failed silently, or has succeeded but failed to communicate. Mitigating this requires explicit timeout logic external to the business services themselves.
//
// A common technique is to introduce a lightweight watchdog or process monitor service that subscribes to all saga events and keeps a deadline ledger keyed by the correlation ID. Whenever it
// observes a USER_CREATED event, for example, it records that a follow-up PAYMENT_SUCCESS or
// BOOKING_FAILED message must be seen within, say, five minutes. If the deadline passes, the
// watchdog emits a synthetic timeout event, such as BOOKING_TIMEOUT, that triggers compensation
// just as a real failure would.
//
// Another safeguard is the transactional outbox pattern. The booking service writes its intent to
// publish BOOKING_SUCCESS to the same database transaction that saves the booking record, and a
// background outbox dispatcher guarantees that the event is emitted even if the service crashes. In
// practice, teams can combine both the outbox pattern and the watchdog for at-least-once delivery
// and liveness, to close the gap that pure choreography leaves open.
//
// We can also note that our remediation steps are relative to the operation. Our payment service is
// likely a wrapper around a third-party payment engine that will also write a local database record
// of the payment operation. Given the saga’s lack of completion, it will not remove the payment
// record but mark it as a refunded payment or cancel it in its remediation steps.
//
// While thisis not a like for like reflection of a local transaction would undo a database write, a rollback might look different for each service based on the business rules or nature of the operation.
// We also note that our rollback did not encompass every service, as our business rules recommend
// retaining user registration information for future reference.
//
// The choreography pattern assumes that every service can undo its work; yet, nothing guarantees
// that the compensating step will succeed on the first attempt. For instance, a payment refund may
// fail due to the payment provider being offline, the user’s card network being down, or a concurrency conflict occurring within the payment database. If the compensation cannot be completed,
// the saga is now in its most precarious state, where forward work has been rolled back in some
// services (appointments are canceled) but not in others (money is still captured).
//
// Robust systems address this in layers. At the infrastructure level, the refund command is placed on
// a retry policy with exponential backoff so that transient outages clear automatically. After a specified number of retries, the message is moved to a dead-letter queue, triggering an alert. Finally, the
// watchdog described earlier maintains a compensation outstanding flag for each saga. Suppose the
// flag remains set beyond a service-level agreement (for instance, thirty minutes for financial settlements). In this case, the monitor escalates to a dedicated human-resolution queue, where support
// staff can inspect the correlation ID, verify partial rollbacks, and execute a manual refund if necessary.
//
// By acknowledging that compensations themselves are fallible and by providing automated retries, dead-letter handling, and human fallback, a choreography saga can recover gracefully even
// when its safety net tears.
//
// In a reliable message bus, duplicate delivery is not a bug but a design premise, so every handler,
// including those that reverse work, must behave correctly if invoked more than once. When the
// payment service receives a BOOKING_FAILED event, it issues a refund. However, if network jitter
// forces the booking service to republish the same failure, the payment logic will fire again unless
// it is guarded. The solution is to store a deduplication key, composed of the correlation ID and the
// event type (or a monotonic event sequence), in an idempotency table within the payment database.
// Before processing, the handler checks whether that key already exists; if so, it acknowledges the
// message and returns without initiating a second refund. Because refunds usually interact with
// an external gateway, an additional level of idempotency, often an idempotency key in the gateway’s API, is prudent to stop the call from crediting the customer multiple times if the payment
// service itself retries after a crash. Treating compensations as first-class, idempotent operations
// prevents a recovery path from becoming a new source of inconsistency.
//
// In a choreography-based saga, apparent strength lies in its simplicity and autonomy of service.
// Each microservice is responsible only for its local transaction and for emitting events that downstream services consume, which keeps coupling low and allows individual teams to evolve their
// services independently. Because each step can publish its success or failure asynchronously, you
// can even fan out a single initiating event, such as BOOKING_CONFIRMED, to multiple consumers in
// parallel. This parallelism can dramatically reduce end-to-end latency when there is no ordering
// dependency between those operations.
// However, that very flexibility becomes a liability once implicit service dependencies creep in. If
// two or more consumers rely on the same event, this can lead to race conditions, inconsistent states,
// or subtle failures. In such cases, you either need to shard your events into finer-grained types or
// impose extra logic on the consumers to delay their work until prerequisite events have arrived.
// Both approaches reintroduce complexity into what was intended to be a simple, autonomous flow.
// Observability is another area where pure choreography can strain an organization’s tooling. Because the saga unfolds as a series of messages across multiple queues and process boundaries,
// tracing a single business transaction requires a robust distributed-tracing system (such as OpenTelemetry), centralized logs annotated with correlation IDs, and ideally, some form of eventstream visualization or workflow dashboard. Without those, even a five‐step saga can turn into
// a tangle of invisible handoffs, making root‐cause analysis and recovery exercises painfully slow.
// The more participants and compensating paths you add, the more critical it becomes to invest
// in these cross‐cutting monitoring and tracing capabilities.
// Taken together, choreography shines in straightforward, loosely coupled flows where latency
// and autonomy are paramount; however, it can become fragile and opaque as the number of
// services, implicit dependencies, and failure modes increases. At that point, introducing a central
// orchestrator can help by making the entire workflow explicit and easier to observe and control.
// For this reason, we will review another saga pattern, orchestration, which implements a central
// point of control.
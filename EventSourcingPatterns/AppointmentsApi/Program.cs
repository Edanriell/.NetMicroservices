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

// Event sourcing is a powerful architectural pattern that stores a system’s state as a series of immutable events. These events represent changes to the system over time rather than storing the
// current state directly. By creating and storing events, developers can achieve a more granular
// level of understanding about the evolution of a system’s state, making it particularly beneficial
// for applications that require robust audit trails, state reconstruction, or real-time processing.

// What are events?
// An event, within the context of software development, refers to an immutable record of an occurrence within the system, typically resulting from the successful processing of a command. They
// are usually stored in JSON or alternative universal formats (e.g., Avro, Protobuf, etc.) to ensure
// system-agnostic compatibility and support versioning. They are then used to carry out additional
// actions in the background. For instance, in our healthcare management system, an event could
// be tied to operations such as the following:
// AppointmentCreated: A patient books an appointment
// DoctorAdded: A new doctor has been added to the system
// PaymentProcessed: A payment is completed
// DiagnosisAdded: A new record has been added to a patient’s medical history
// Events are immutable, meaning they cannot be altered once recorded. This immutability is fundamental to ensuring the integrity and reliability of events. Events bring several advantages to
// modern software development:
// Auditability: By recording every change as an event, you can recreate a complete history
// of system activity, which is invaluable for compliance and troubleshooting.
// Decoupling: Events promote loose coupling between components. Event producers do not
// need to know about the consumers, enabling the independent evolution of system parts.
// Scalability: Event-driven systems can scale more effectively by distributing event processing across multiple consumers or microservices. This means that the number of consumers
// can be increased on demand when “too many” messages can be processed. Increasing
// the number of consumers will ensure efficiency on demand.
// Reproducibility: Since events are immutable, you can replay them to reconstruct the system’s
// state at any given point, particularly useful for debugging and testing. For context, events
// being immutable means they cannot be modified after they are created. This is usually accomplished through versioning, cryptographic hashing, or using an append-only data store.
// Real-time processing: Events enable real-time updates and actions. For instance, a payment event can trigger an inventory update or customer notification.
// Flexibility in data modeling: Events store the “why” behind state changes, providing
// richer context and enabling new insights as your application evolves.
// In several cases, events are used for analytics purposes, notifications, and even to establish an
// audit trail of all data operations in the system. Given the versatility of how events can be used,
// their structure must be established and consistent to ensure that they can fulfill the system’s
// needs. Let us review some of the defining characteristics of events. 
using AppointmentsApi.Services;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Notification.Service;

var builder = WebApplication.CreateBuilder(args);
// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddDbContext<AppointmentContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));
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

var app = builder.Build();
// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment()) app.UseDeveloperExceptionPage();
app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();

// Aggregator pattern

// The Aggregate pattern is a powerful tool in microservices architecture that facilitates data
// consolidation from multiple services into a single response. By implementing this pattern, we
// can create efficient, scalable, and user-friendly APIs that abstract the complexities of underlying
// microservices, improving system performance and simplifying client interactions.

// Our healthcare management systems will access data from several services with each UI request.
// Consider a UI that allows a clinician to access a patient’s comprehensive profile, including personal
// information, medical history, current medications, upcoming appointments, and billing details.

// Each of these data segments might reside in separate services:
// • Patient service: Manages personal and demographic information.
// • Medical history service: Stores past medical records and treatment history.
// • Appointment service: Handles scheduling and appointment details.
// • Billing service: Invoices and payment information.

// When a user accesses the patient dashboard, the UI initiates requests for each service. These
// requests must occur in parallel or sequentially, depending on the architecture, to avoid delays.

// For example, the flow of requests made by the UI might look like this:
// 1. Send a GET request to the Patient Service API (/api/patient/{id}).
// 2. Send a GET request to the Medical History Service API to retrieve the patient’s medical
// records (/api/medical-history/{patientId}).
// 3. Send a GET request to the Appointments Service API to retrieve the patient’s appointments
// (/api/appointments/{patientId}).
// 4. Send a GET request to the Billing Service API to retrieve the patient’s payment information (/api/billing/{id}).

// Also, remember that each request might require specific authentication tokens, headers, and
// query parameters tailored to the service being accessed. This pattern is reminiscent of the
// synchronous communication patterns we explored in a previous chapter. Given the number of
// network roundtrips, each service call introduces some lag and latency, and recall that they all
// add up to impact the UI’s performance.

// The UI would call the aggregator to handle all microservice interactions, aggregate the data,
// and return a consolidated response. This would simplify the UI logic, reduce latency, and
// centralize error handling, making the system more efficient and maintainable. This is the first
// step in implementing the Aggregator pattern, which abstracts the complexity of multiple service
// interactions and provides a streamlined and efficient communication channel. 

// This method reduces the number of client-server interactions and centralizes error handling and
// data formatting, resulting in a more efficient and user-friendly system. The UI sends a single
// request to the aggregator service for a consolidated patient dashboard. The UI does not need to
// know the individual services’ endpoints, data formats, or authentication mechanisms. 

// Security benefits
// • The UI communicates only with the aggregator, minimizing direct exposure to microservices.
// • Authentication and authorization can be centralized, ensuring consistent enforcement of security policies.
// • Sensitive credentials or tokens required by individual services are hidden from the UI.
// • Fewer API endpoints are directly accessible from the UI, reducing the system’s overall attack surface.
// • The aggregator can sanitize and validate data received from microservices before sending it to the UI.
// • End-to-end encryption can be enforced for data flows between the UI, aggregator, and microservices.

// Optimization benefits: Reduced network overhead since the UI makes fewer requests
// to different services. A single request to the aggregator service reduces the number of
// network round-trips.
// Requests to microservices can be handled in parallel by the aggregator, reducing
// the time spent waiting for responses.
// Caching can be implemented in the aggregator, serving repeated or frequently
// requested data faster than querying individual services.

// Failure management benefits:
// • The aggregator can detect failures in individual microservices and return partial data
// to the UI, ensuring the application remains functional even when some services are
// down. Since the aggregator intercepts the data before it is forwarded, additional quality
// and sanitization logic can be included to assess and adjust inconsistencies in the data.
// • The UI does not need to handle individual service errors. The aggregator
// consolidates error handling and provides a unified response with detailed error
// information when necessary.
// • Retry mechanisms can be centralized in the aggregator to handle transient failures.
// • The aggregator provides a single point for tracking and logging requests, errors,
// and performance metrics, simplifying debugging and incident response.

// Data transformation benefits:
// • The aggregator can transform data from multiple services into a cohesive response
// tailored to the UI’s needs.
// Example: combining patient, appointment, and billing services responses into a
// PatientDashboard object simplifies UI rendering.
// • The aggregator shields the UI from changes in individual microservice schemas. If
// a microservice updates its API, the aggregator handles the adaptation, maintaining
// consistency for the UI.
// Example: If the Medical History service changes a field from diagnosis to
// condition, the aggregator translates this for the UI, avoiding disruptions.
// • The aggregator can add calculated fields or enrich responses with additional
// information.
// Example: Adding a fullName field by concatenating firstName and lastName
// from the Patient service.

// While these are compelling benefits of using an aggregator, it is essential to note that this
// aggregator can become a single point of failure. If the aggregator goes down, all clients relying on
// it lose access to every underlying data source, regardless of whether those sources remain healthy.
// While the aggregator introduces potential risk, it opens significant scalability possibilities when
// designed correctly. Here are some design factors to consider:

// • Horizontal scaling: Employ a frontend load balancer that evenly distributes incoming
// traffic across multiple aggregator nodes, automatically adjusting to instance health and
// capacity.
// Define dynamic scaling rules based on real-time metrics: CPU usage, request latency, and
// queue depths. This ensures the aggregation layer grows to meet demand, then contracts
// during lulls to optimize costs.
// • Asynchronous processing: Leverage message queues for long-running or nonlatencysensitive operations. Requests are enqueued and processed by worker pools,
// smoothing spikes in traffic and preventing request storms from overwhelming downstream
// APIs.
// • Sharding and partitioning: If the aggregator must maintain in-flight tracking or
// correlation state, partition workloads by customer, geographical region, or API category.
// Each shard scales independently and minimizes contention.

// Combining redundancy, careful state management, and intelligent loadshedding techniques, an
// API aggregator can evolve from a potential bottleneck into a robust, highly scalable core of your
// distributed system.
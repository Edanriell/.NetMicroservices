using System.Reflection;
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
builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly()));
var app = builder.Build();
// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment()) app.UseDeveloperExceptionPage();
app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();

// Command Query Responsibility Segregation
// The CQRS pattern is derived from the CQS pattern, which stands for Command-Query Segregation. This pattern states that every method should perform an action (a command) or return data
// (a query), but never both. This principle laid the groundwork for cleaner and more predictable
// code bases by ensuring that methods had a single responsibility. However, CQS was primarily
// focused on improving code-level design rather than addressing architectural concerns in largescale systems.

// Looking more closely, it can be argued that CQS only accounts for one data store, meaning we
// read/write operations against the same database

// CQRS extends the CQS principle to the architecture level, solving the challenges posed by using
// a single model for queries and commands. A shared model often leads to inefficiencies in traditional monolithic or layered architectures as the system scales. Complex queries might require
// over-fetching or under-fetching data, while commands demand precise, atomic state changes.
// Optimizing a single model for these diverse requirements often results in a cumbersome and
// fragile design.

// The concepts of over- and under-fetching relate to how much data is processed in a request. It
// is generally good practice in standard database querying that when you want data, you attempt
// to retrieve the exact data you require instead of getting too much or too little for the context.
// Given this best practice, we want to begin this at the software level and get the data we need to
// complete a request. Getting more data than necessary introduces unnecessary latency and can
// result in excessive data processing.

// The CQRS pattern addresses this challenge by introducing a clear separation of concerns. Commands are responsible for actions that change the system’s state, such as creating, updating, or
// deleting resources. Queries, however, handle data retrieval, delivering the information required
// in the most efficient format possible. This separation enables developers to tailor the underlying
// models and infrastructure to the unique requirements of each operation.

// IMPORTANT!
// CQRS suggests having separate data stores, one for write operations and another for read operations. For instance, the write model might employ a transactional database optimized for consistency, given its strict adherence to the Atomicity, Consistency, Isolation, and Durability (ACID)
// principles. In contrast, the read model could leverage a denormalized, cache-friendly structure
// designed for speed, such as a cache (Redis, Memcached, etc.) or NoSQL (MongoDB, Cosmos DB,
// etc.) data store. Implementing multiple data stores is not always an option, nor is it a must.

// CQRS has gained much acclaim since its introduction in development and is touted as a staple of
// microservice design. However, it is not unique to or required for microservices. It also adds a new
// level of complexity to the development effort, requiring more specific classes and code to be written.
// This can lead to project bloat, increased code complexity, and overhead in development effort.

// Benefits of the CQRS pattern
// CQRS is about splitting a single model into two variations, one for reads and one for writes. The end
// goal, however, is an improved system architecture. The first benefit of this approach is scalability.

// Assessing your system’s read/write workload is essential. Read operations are more intensive than
// write operations because one read may require data from several tables, resulting in joins and
// additional filters, which reduce data retrieval speed and efficiency. Each request might have its
// own requirements based on the data’s appearance. One school of thought encourages employing a data store dedicated to and optimized for reading operations. This allows us to scale read
// operations separately from write operations.

// An example of a dedicated read store is a data warehouse, where some form of data transformation
// pipeline constantly transforms data from the write data store, a normalized relational database.
// Another commonly used technology is NoSQL databases such as MongoDB or Cosmos DB. The
// data constructs provided by the data warehouse or NoSQL databases represent a denormalized,
// read-only version of the data from the relational data store.

// The second benefit is performance. Though it goes hand in hand with scalability, there are different dynamics that we consider. Using separate data stores isn’t always a viable option, so there
// are other techniques that we can employ to optimize our operations that wouldn’t be possible
// with a unified data model. For instance, we can apply caching to queries involving read operations.
// We can also employ database-specific features and fine-tuned SQL statements for our requests.

// Another benefit that we can reap from this pattern is simplicity. This sounds contradictory, given
// that we mentioned complications earlier in this chapter, but it depends on the lens you use to
// assess the rewards you will reap in the long run. Commands and queries have different needs,
// and using one data model to suit both needs is unreasonable. CQRS forces us to consider creating
// specific data models for each query or command, which leads to more maintainable code. Each
// new data model is responsible for one operation, and modification therein will have little to no
// impact on other aspects of our program.

// It is said that when you have a hammer, everything looks like a nail; when you hear of a new pattern,
// you may feel the need to use it everywhere. Please consider this pattern carefully before using it
// and ensure its value in the application is justified.

// Disadvantages of the CQRS pattern
// Every pattern we consider must be investigated thoroughly for its value and potential drawbacks.
// We always want to make sure that the benefits outweigh the disadvantages and that we won’t live
// to regret these significant design decisions. CQRS is not ideal for applications that will perform
// simple CRUD operations.

// As stated, it is behavior- or scenario-driven, so you can justify the use cases before you take the
// plunge. The pattern is based on the concept of carrying out a command or completing a query,
// and in effect, it will lead to a perceived duplication of code since it promotes the idea of separation
// of concerns and encourages commands and queries to have dedicated models. 

// On a personal note, I have seen development leads with the best intentions implementing CQRS
// in projects that didn’t require it. The project was overcomplicated, confusing new developers
// about where things went.

// As we have seen, multiple data storage areas are justified when using CQRS, arguably its most complete implementation. Once we introduce numerous data stores, we introduce data consistency
// problems. We must implement event-sourcing techniques and include service-level agreements
// to inform users of the potential gap between our read/write operations.

// We also must consider the additional infrastructure and general operation costs when we have
// multiple databases. With various databases come numerous potential points of failure and the
// need for further monitoring and fail-safe techniques to ensure the system runs as smoothly as
// possible, even in the face of outages.

// CQRS can add value to a project when it is applied sensibly. When your project has complex
// business logic or a distinct need to separate data stores and read/write operations, then CQRS
// will shine as an appropriate architectural choice.
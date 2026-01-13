using AppointmentsApi.Handlers;
using AppointmentsApi.Services;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Notification.Service;
using Polly;
using Polly.Extensions.Http;

var builder = WebApplication.CreateBuilder(args);
// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddDbContext<AppointmentContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));
// Register PatientsApiClient
builder.Services.AddHttpClient<PatientsApiClient>(client =>
    {
        client.BaseAddress = new Uri(builder.Configuration["ApiEndpoints:PatientsApi"]);
    }).AddPolicyHandler(GetRetryPolicy())
    .AddPolicyHandler(GetCircuitBreakerPolicy());


// Register DoctorsApiClient
builder.Services.AddTransient<JwtAuthHandler>();
builder.Services.AddTransient<ApiKeyHandler>();

builder.Services.AddHttpClient<ExternalApiService>(client =>
    {
        client.BaseAddress = new Uri(builder.Configuration["ThirdPartyApi:BaseUrl"]);
    })
    .AddHttpMessageHandler<ApiKeyHandler>();

builder.Services.AddHttpClient<DoctorsApiClient>(client =>
    {
        client.BaseAddress = new Uri(builder.Configuration["ApiEndpoints:DoctorsApi"]);
    })
    .AddHttpMessageHandler<JwtAuthHandler>();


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
builder.Services.AddHostedService<OutboxProcessor>();


// Register the RedisCache service
builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = builder.Configuration.GetConnectionString("RedisConnection");
});


var app = builder.Build();
// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment()) app.UseDeveloperExceptionPage();
app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();

static IAsyncPolicy<HttpResponseMessage> GetRetryPolicy()
{
    return HttpPolicyExtensions.HandleTransientHttpError()
        .OrResult(r => !r.IsSuccessStatusCode)
        .Or<HttpRequestException>()
        .WaitAndRetryAsync(5, retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)),
            (exception, timeSpan, context) =>
            {
                // Add logic to be executed before each retry, such as logging or reauthentication
            });
}

static IAsyncPolicy<HttpResponseMessage> GetCircuitBreakerPolicy()
{
    return HttpPolicyExtensions
        .HandleTransientHttpError()
        .CircuitBreakerAsync(5, TimeSpan.FromSeconds(30));
}

// The Backend for Frontend (BFF) pattern creates distinct gateways optimized specifically for
// different frontend applications, such as web, mobile, or third-party integrations. This ensures
// that each client receives the data they need in the most efficient format possible.
// To understand the API gateway pattern and its necessity, we must review the fundamentals of
// service-oriented architecture and how these solutions are architected. The service-oriented architecture includes three main layers in an application:
// • Client: Also referred to as a fronted client, this is what the user sees, and is designed to
// consume data from an API. Its functionality is generally limited to the API’s available
// functions, and a frontend developer can leverage several techniques to expose functionality to the end user.
// • Server: Also referred to as the backend, this section houses the API and the business logic.
// The client app is driven by the services made available in the backend.
// • Database: The database is the heart of this application since it stores all the data used by
// the API backend and is displayed on the frontend. Recall that in microservices, multiple
// databases may be used by various services.
// This application layout is popular in monolithic applications, where all necessary frontend functionality is contained in a single API. This effective development method has been instrumental in
// creating many successful and robust applications. We have, however, explored the downsides of a
// monolithic approach, where the API might become bloated and difficult to maintain in the long run. 
// While microservices architecture results in an application built with a service-oriented approach,
// we must recognize that our client will need to monitor several backends or APIs and be smart
// enough to orchestrate calls for each user request. In this setup, the client takes on the task of sequencing requests, managing dependencies, handling retries, and combining partial responses.
// This not only complicates the frontend logic but also tightly integrates the client with the internal
// backend structure. As a result, even minor changes to service contracts or routing can cause ripple
// effects, requiring frontend updates. Additionally, this approach increases latency and reduces
// resilience, since clients are now responsible for coordinating calls across distributed services
// that can fail or degrade independently. This is a significant load for the part of the application
// that should be the least complex.
// This is where we introduce an API gateway. This gateway will sit between our services and the
// client application, simplifying communication between the two and providing a crucial layer
// of abstraction between the microservices and the client UI. It acts as the unified front door to a
// distributed system. For the client, it will expose a single base URL, which the client will interact
// with and view as a unified API service; to the microservices, it will act as a conduit, forwarding
// requests from the client to the appropriate microservice. Let us review the advantages of introducing an API gateway.
// Advantages of an API gateway
// When a client’s request is received, the gateway interprets it, transforms the data if necessary,
// and then forwards it to the corresponding microservice. We can implement orchestration and
// result aggregation for situations where multiple microservices may need to be called and return
// more accurate data representations to the client as required.
// This may sound redundant, considering that the aggregator pattern also facilitates these actions;
// however, using an API gateway often yields superior results. When orchestration and aggregation
// logic reside in a dedicated aggregator service, it introduces additional complexity. When new
// service interactions are required, developers must manually extend the aggregator’s logic, which
// can potentially increase the risk of code duplication and maintenance overhead. An API gateway
// centralizes orchestration logic, simplifying the handling of multiple backend requests, efficiently
// aggregating responses, and isolating complex logic from individual microservices. This results
// in cleaner, more maintainable service implementations.
// Using an API gateway for orchestration and result aggregation enforces a clear separation of responsibilities. Microservices focus on domain-specific logic without concern for how their responses
// are aggregated, while the API gateway orchestrates service interactions, aggregates results, and
// formats client-specific responses. This distinction helps maintain the purity and simplicity of the
// microservices, keeping them highly cohesive, independently deployable, and easily maintainable.
// Our API gateway also has built-in capabilities for centralizing the following tasks for our microservices:
// • Centralized logging: From the API gateway, we can centrally log all traffic to our various
// endpoints and track success and error responses from downstream services. This is advantageous because it spares us the need to implement redundant request/response logging
// in each service, helping to avoid an overly dispersed or “chatty” log collection. Using an
// API gateway allows us to centralize our implementation, prioritize what gets written to
// the log, and better catalog the outcomes of synchronous operations. We can also use the
// gateway to track and log statistics and response times of calls to the downstream services.
// • Caching: Caching acts as a temporary data store that comes in handy when the primary
// data source is offline or when we need to reduce the number of times the service is called.
// We can utilize a caching layer in the gateway to enhance our application’s performance
// and improve its resilience. With proper coordination and customization, we can utilize
// caching for high-speed read operations on high-traffic endpoints and even use it to handle
// partial failures, where we use cached data for a response when a service is unavailable.
// Security: Securing microservices can be a tedious and technical task. While individual
// services may have specific authorization rules, implementing standard security measures
// across multiple services can result in increased development overhead. We can centralize
// security measures at the gateway level using an API gateway. This can remove the burden
// from the microservice to authenticate and authorize access to resources, as the gateway
// will manage most of these requirements. We can also implement IP whitelisting at this
// level and limit access to an approved list of IP addresses.
// • Service monitoring: We can configure our API gateway to perform proactive health checks
// on downstream services. As previously discussed, health checks or probes help us ascertain the status of our services. Since the gateway will need to forward requests, it is vital
// to determine the health of a downstream service before attempting an operation. As the
// gateway can determine the health of a service, it can be configured to handle failures and
// partial failures gracefully, for example, by routing around unhealthy instances.
// • Service discovery: Our gateway must know the addresses of all services and how to transform and forward requests as needed. For this, a register of all the downstream services
// is required. This allows the gateway to efficiently locate and route requests to available
// service instances, effectively wrapping around the individual service endpoints and exposing a singular, stable address to the client application.
// • Rate limiting: We sometimes want to limit the number of requests that can be sent quickly,
// from the same source, with the suspicion that such an activity might be a denial-of-service (DoS) attack on a service endpoint. We can implement generic rules that govern how
// often endpoints can be accessed using the API gateway.
// • Scalability: An API gateway facilitates scalability by supporting features such as horizontal scaling, load balancing across service instances, and integration with auto-scaling
// capabilities. Manually coded aggregators require additional development overhead to
// handle these scenarios effectively. The gateway’s flexibility in handling new client-specific
// demands or introducing new endpoints without extensive coding greatly enhances the
// adaptability of the microservices ecosystem.
// Once again, the most essential aspect of the gateway’s implementation is that it takes much of
// the responsibility away from our client, making scaling and diversifying client code much easier.
// Figure 11.2 shows the client, a gateway, and microservices.
// Disadvantages of an API gateway
// While the advantages are clear and irrefutable, we must also be aware of the downsides of introducing an API gateway. An API gateway is a central hub for all incoming client requests. If not designed for
// redundancy, fault tolerance, and high availability, it can become a single point of failure, potentially
// leading to significant downtime if it experiences issues. Therefore, you must implement redundancy
// and failover strategies, typically by deploying multiple gateway instances behind a load balancer.
// Relying on an API gateway might encourage tight coupling to gateway-specific features, potentially undermining the microservices architecture’s decentralized and autonomous nature. This
// risk arises if domain-specific logic or business rules leak into the gateway instead of remaining
// within the microservices. Separate concerns between gateway responsibilities and microservices.
// Keep the gateway logic minimalistic, pushing domain-specific logic into individual microservices.
// Using an existing commercial or off-the-shelf gateway may limit flexibility, as it forces architectural
// constraints dictated by the gateway’s design choices. This can impact your system’s custom or unique
// requirements, leading to vendor lock-in and making future migration complex and costly. Evaluate
// whether custom-built API gateway solutions or plugins are necessary to meet your unique requirements.
// IMPORTANT!
// Reverse proxy
// A reverse proxy is an intermediary server that sits between client applications and backend
// servers. It is tasked with forwarding client requests to appropriate backend resources. Acting on
// behalf of the backend servers, a reverse proxy retrieves data and returns it to the client, providing
// an abstraction that isolates clients from internal infrastructure details. A reverse proxy primarily
// serves several key functions, including the following:
// • Load balancing: Evenly distributes incoming requests among multiple backend servers,
// ensuring efficient resource usage, optimizing performance, and enhancing system reliability and fault tolerance
// • Security and protection: Shields backend servers from direct external exposure, minimizing the risk of attacks such as distributed denial-of-service (DDoS), malicious request
// handling, and unauthorized access attempts
// • Caching: This method stores copies of frequently accessed data or responses, significantly
// reducing response time and lowering the load on backend servers
// SSL/TLS termination: This function handles encryption and decryption tasks, removing
// computational overhead from backend servers and centralizing the management of SSL
// certificates
// • Compression: This process compresses responses from backend servers before sending
// them to clients, improving bandwidth utilization and reducing latency
// A reverse proxy is a deliberately thin-edge component that does only transport-level work, while
// presenting a single, friendlier entry point to the outside world. The term façade is used more often
// than API gateway when describing them because they stop at networking concerns and, barring
// extremely advanced and flexible systems, do not inject business-aware logic, such as JSON Web
// Token (JWT) validation, quota enforcement, payload transformation, or service aggregation.
// Since they are so lean, the overhead that they introduce is minimal, making them ideal when
// raw throughput is paramount.
// Popular examples of reverse proxies are NGINX, HAProxy, and Apache HTTP Server. These solutions are configured manually and often require service restarts to apply updates. 
// YARP is a modern, highly extensible, and configurable reverse proxy built using .NET technology.
// Unlike traditional standalone reverse proxies, YARP is not a dedicated server application; rather,
// it is a middleware library that integrates seamlessly into .NET applications. One of its most significant advantages is the ability to customize. YARP allows developers to tailor proxy behavior to
// their specific application requirements with minimal friction, using familiar tools and patterns.
// YARP also offers numerous extension points, enabling the injection of custom logic at various stages
// of the request and response life cycle. This means developers can incorporate additional features
// or modify default behaviors using standard C# code, leveraging existing knowledge and skills. Its
// direct forwarding model supports scaling across multiple domains and backends, a rare capability
// among traditional reverse proxies. Additionally, Microsoft’s active development and maintenance
// of YARP ensure it remains aligned with the latest industry standards and best practices.
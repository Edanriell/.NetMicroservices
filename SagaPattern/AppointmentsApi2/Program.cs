using System.Reflection;
using AppointmentsApi.Consumers;
using AppointmentsApi.Data;
using AppointmentsApi.Services;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Notification.Service;
using Shared.Data;
using Shared.SagaOrchestrator;

var builder = WebApplication.CreateBuilder(args);
// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddDbContext<AppointmentContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddDbContext<EventStoreDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("EventStoreDatabase")));

builder.Services.AddDbContext<BookingSagaDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("SagaDbContext")));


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
    x.AddConsumer<AppointmentCanceledConsumer>();
    x.AddConsumer<AppointmentCreatedConsumer>();
    x.AddSagaStateMachine<BookingStateMachine, BookingSagaState>()
        .EntityFrameworkRepository(r =>
        {
            r.ConcurrencyMode = ConcurrencyMode.Pessimistic;
            r.AddDbContext<DbContext, BookingSagaDbContext>();
            r.UsePostgres();
        });

    x.UsingRabbitMq((context, cfg) =>
    {
        // Configure the receive endpoint
        cfg.ReceiveEndpoint("appointment_created_queue", e =>
        {
            e.PrefetchCount = 1; // Fetch one message at a time
            e.UseConcurrencyLimit(1); // Process one message at a time
            e.ConfigureConsumer<AppointmentCreatedConsumer>(context);
        });
        // Configure saga endpoints
        cfg.ConfigureEndpoints(context);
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

// When we think of orchestration, we think of coordination. An orchestra is a coordinated group
// of musicians working together to produce a unified sound. Each musician plays their part, but
// they are led by a conductor who guides them along the same path.
// The orchestration method of implementing a saga is not significantly different in terms of requiring a central point of control, much like a conductor. All services are monitored by a central
// point of control to ensure they perform their role effectively and report any failures accordingly.
// The central control is referred to as an orchestrator, a microservice that sits between the client
// and all other microservices. It handles all the transactions, telling participating services when
// to complete an operation based on feedback received during the saga. The orchestrator executes
// the request, tracks and interprets the request’s state after each task, and handles the remediation
// operations as necessary.
// While you can hand-craft a saga orchestrator as a simple microservice that listens for events
// and invokes downstream services, many teams opt instead for purpose-built workflow engines
// that provide durability, state management, retry policies, and monitoring out of the box. This
// is where platforms that are designed to model complex, long-running processes as code shine.
// Some examples are the following:
// • Temporal: An open source, code-centric workflow engine designed for writing reliable,
// long-running applications. Temporal exposes rich observability through built-in metrics
// and a web UI that lets you inspect in-flight workflows, view their event histories, and
// trigger ad hoc retries or compensations. Because workflows are ordinary code, teams
// can leverage their existing unit-testing frameworks to write automated tests for complex
// branching logic and failure scenarios, making Temporal a popular choice for microservices
// orchestration in polyglot environments.
// • Cadence: The upstream, early version of the Temporal server, initially developed at Uber.
// It includes features such as hierarchical namespaces for multi-tenant isolation, flexible
// task routing, and pluggable persistence backends (e.g., Cassandra or MySQL). Cadence
// also supports workflow versioning, cron scheduling of workflows, and external signal
// handling, enabling human-in-the-loop approvals or manual interventions in an otherwise
// automated saga. Although Temporal has largely overtaken Cadence in community momentum, Cadence remains in production for many large-scale users and can be an appealing
// option when teams value its tried-and-tested stability and its lighter operational footprint.
// AWS Step Functions: A fully managed orchestration service provided by Amazon Web
// Services (AWS). It allows you to define serverless workflows as state machines using either
// the Amazon States Language (a JSON or YAML-based DSL) or through higher-level SDKs
// such as the AWS CDK. A Step Functions workflow consists of states, tasks, choices, parallel branches, wait states, and retries. With the Express Workflows tier, Step Functions
// also supports high-throughput, short-lived workflows at a fraction of the cost, making
// it easy to glue together microservices in a pay-as-you-go model without standing up any
// orchestration infrastructure yourself.
// • Azure Durable Functions: An extension of Azure Functions that provides first-class support for writing stateful serverless workflows in C# or JavaScript. You author orchestrator
// functions that call out to activity functions; Durable Functions transparently checkpoints
// their progress to Azure Storage so that you can write synchronous-looking code that executes asynchronously under the covers. Out-of-the-box patterns include function chaining, fan-out/fan-in parallelism, human interaction via external events, and time-based
// durable timers. Because orchestrations run in a managed Azure environment, you benefit
// from automatic scaling, built-in monitoring, and seamless integration with other Azure
// services. Durable Functions also support function orchestration retries and exception
// handling, allowing you to implement compensating actions or compensation scopes in
// case of downstream failures.
// • Camunda: An open source workflow and decision automation platform built around the
// BPMN 2.0 and DMN standards. Unlike code-first engines, Camunda emphasizes a model-driven approach: business analysts can draw process diagrams in a graphical editor
// and deploy them to a lightweight process engine. For microservices teams, Camunda
// integrates via a worker-pattern SDK or an external task mechanism, allowing services
// to claim work items and complete them asynchronously. In addition to orchestration,
// Camunda’s decision engine (DMN) enables you to externalize business rules and execute
// them declaratively. This combination of visual modeling, standards compliance, and robust tooling makes Camunda well suited for organizations seeking both developer agility
// and business-user visibility into complex orchestrations.
// Let us revisit our appointment booking operation from the perspective of the orchestration saga
// implementation:
// 1. The user submits a registration and appointment booking request (client request).
// 2. The orchestrator centrally stores the data needed for the services participating in the saga.
// 3. The orchestrator calls the registration service, which stores the new user’s data and responds with a success message.
// 4. The orchestrator then sends a request to the payment service and listens for the outcome
// of the payment operation.
// 5. The orchestrator moves to trigger the appointment booking service, which processes the
// appointment booking accordingly and responds to the orchestrator.
// 6. The orchestrator finally triggers the document upload service, uploads the documents,
// and adds a record to the document service data store.
// 7. The orchestrator then responds to the client, updating the state of the operation and
// responding to the client with the overall result.
// Fundamentally, the orchestrator occupies a central role not merely as a passive observer of events,
// but as the active conductor that issues commands to each participant service and then waits for
// their replies in the form of events. Technically, those commands can be implemented in one of
// two fundamental ways: synchronous REST or asynchronous messaging.
// While it may seem straightforward to have the orchestrator perform an HTTP POST to the appointment service and immediately block until it returns 200 OK, this tight coupling sacrifices many of
// the resilience benefits that motivated the use of a saga in the first place. A more robust approach
// is for the orchestrator to send a command message into a queue or topic that the appointment
// service subscribes to.
// So, instead of services communicating via HTTP, they emit events that describe their outcomes. That
// unidirectional flow, from orchestrator to service, and from service to orchestrator, separates intent
// from result. It also enables the orchestrator to manage long-running processes. Rather than holding
// an open HTTP connection for minutes while a human approves an insurance claim, the orchestrator
// can pause in its state machine until it receives the next relevant event. Under the covers, most workflow engines or custom orchestrators treat each incoming event as a trigger to resume the saga’s state
// machine, evaluate compensation branches, and then send the next command or conclude the process.
// By explicitly distinguishing commands from events, an orchestrated saga built on messaging
// achieves loose coupling, resilience to partial failures, and clear observability through correlation
// IDs. It thereby preserves the autonomy of each microservice while still allowing a single, consistent workflow to span multiple bounded contexts.
// The orchestrator is the central authority of the saga, deciding whether to proceed to the next step.
// Let us review what a rollback operation might look like. 
// Rolling back is the most essential part of implementing a saga, and like the choreography pattern,
// we are governed by the business rules of the operation and individual service operations.
// When a downstream step in an orchestrated saga fails, the orchestrator’s first task is to recognize that
// failure event and mark the overall workflow as having encountered an error. It then looks up which
// earlier step or steps must be undone to restore a consistent state. For each of those, the orchestrator
// emits a compensating command onto the message bus, and the relevant service consumes that
// command, executes its internal rollback logic, and then publishes an event when it’s done.
// The orchestrator, upon seeing the event, knows that the compensation has succeeded and can
// transition its saga instance to a final, successful state. At that point, it can emit a terminal notification or update the status store so that clients or operators understand that the original booking
// request was not processed and that any money taken has been refunded. Throughout this process, every command and event carries the same correlation identifier, ensuring full end-to-end
// traceability of both the forward and reverse paths of the business transaction.
// The main takeaway is that the services will respond with failure to a central point, which will
// then coordinate the rollback operations across the various services. Reusing the failure scenario
// previously discussed, our orchestration would resemble the following:
// 1. The appointment booking service reports failure to the orchestrator.
// 2. The orchestrator receives the failure notice and calls the payment service to issue a refund.
// 3. The orchestrator will trigger additional clean-up operations needed for data and state
// that may have been stored at the beginning of the operation.
// 4. The orchestrator will notify the client of the operation’s failure.
// A rollback here is arguably easier to implement. This is not because we are changing how or what
// the services do, but because we can ensure the order in which the remediations will occur if that
// order is essential. We can accomplish that without introducing too much more complexity to
// the flow.
// This saga orchestrator is the central controller of the saga process. It receives a command, listens
// for events, and determines the next course of action. MassTransit creates a saga state machine to
// manage this process. A Saga State Machine listens for incoming commands and tracks the status
// of each saga instance. Specific steps control each step of the saga.
// One of the most compelling strengths of the orchestrator-based saga pattern is the degree of
// control it affords over the entire lifecycle of a business process. Because the orchestrator explicitly issues each command in turn, you have precise command over the order of operations, the
// shape of the data flowing between steps, and the exact error-handling logic at each junction.
// This sequential, message-driven choreography means the orchestrator can apply conditional
// branching and enforce global timeouts or retry policies centrally, without scattering that logic
// across every microservice.
// That level of centralized oversight comes at a cost, however. Even though the orchestrator relieves
// each participant of having to watch for every other component’s events, you still must design and
// thoroughly test compensating transactions for every potential failure. Rolling back a successful
// payment, for instance, means the orchestrator must both publish a RefundPayment command
// and then wait for a PaymentRefunded event before it can mark the overall saga as failed. While the
// orchestrator centralizes the workflow, it does not make compensation simple by itself. You still
// need idempotent refund logic, reconciliation with the payment gateway, and database updates
// in the payment service, as well as accommodations for partial failures during the refund process.
// Technically, this sequential flow is enforced by the orchestrator’s state machine, where each
// incoming event triggers a transition to a new state, and only in that state does the orchestrator
// emit the following command. MassTransit wires up dedicated endpoints for both commands and
// events, and the orchestrator’s saga repository persists its current state in a database, allowing
// it to safely pause between steps, survive restarts, and handle duplicate messages idempotently.
// It is essential to remember that while orchestration reduces direct service-to-service coupling,
// every service must still adhere to the commands and events defined by the saga. The appointment booking service, for example, must implement a handler for BookAppointmentCommand
// that respects the expected input contract and emits either BookingSucceeded or BookingFailed.
// In this sense, services remain autonomous in their internal logic but must conform to a shared
// choreography contract established by the orchestrator.
// Because the tight integration with MassTransit’s SagaStateMachine<T> and
// SagaStateMachineInstance can make your saga logic feel coupled to MassTransit’s APIs, one
// mitigation strategy is to isolate your core business workflow definitions into a separate library
// or layer. There, you define pure, framework-agnostic interfaces and data models. The MassTransit-specific state machine and EF repository then become an infrastructure concern that merely
// wires those definitions into the message bus and the database. That separation eases the pain
// of swapping out the messaging framework or evolving your saga logic independently of the
// orchestrator’s plumbing.
// Be sure to scope your need for a saga properly. If your saga has very few steps, a whole state
// machine might be overkill. Sometimes, a more straightforward approach, such as building an
// orchestrator service and tracking states in a table, may suffice. Sometimes, there is a concise
// request → response → done or fail scenario that can be implemented, where the library has many
// advanced features such as timers, concurrency strategies, and advanced transitions that might
// be unused yet still require learning.
// While the built-in EF concurrency support is beneficial, it can add complexity if you’re not already familiar with concurrency tokens. You might have to configure your repository carefully
// for production-scale loads.
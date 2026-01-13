using Ocelot.DependencyInjection;
using Ocelot.Middleware;
using Ocelot.Provider.Polly;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("ocelot.json", false, true);
builder.Services.AddOcelot(builder.Configuration)
    .AddPolly();


var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
await app.UseOcelot();

app.UseHttpsRedirection();


app.Run();

// Ocelot is an open source API gateway developed on the .NET Core platform. It is a simple gateway
// implementation that unifies communication with microservices through abstraction, as we expect
// from a gateway. The Ocelot API gateway transforms incoming HTTP requests and forwards them
// to the appropriate microservice address based on preset configurations.
// It is a popular API gateway technology that can be easily integrated into a .NET Core application
// using the NuGet package manager. Its configurations can be outlined in JSON format, and here, we
// define upstream and downstream routes. Upstream routes refer to the service addresses exposed
// to the client, while downstream routes are the actual addresses of the mapped microservices. We
// can also define the allowed protocols for each upstream service route, allowing for robust control
// over the type of traffic we are willing to accept on a route.
// Ocelot is well documented and extendable. It has built-in features such as the following:
// • Built-in cache management: Ocelot’s cache management lets you store responses from
// downstream services in memory (or a distributed cache) so that identical requests don’t
// always incur the full round-trip.
// • Rate limiter: Rate limiting protects downstream services by throttling the number of
// requests each client (or IP, or API key, depending on your policy) can make over a given
// time window.
// • Support for native .NET Core logging integrations: Ocelot integrates with the standard
// Microsoft logging framework. That means any logging provider you already use in your
// .NET Core apps works out of the box.
// • Support for JWT authentication: JWT authentication lets Ocelot validate tokens issued
// by your identity provider (e.g., IdentityServer4, Auth0, or Microsoft Entra ID) before forwarding requests downstream.
// • Retry and circuit breaker policies (using Polly): Resiliency patterns are critical when
// dealing with flaky networks or unstable services.
// • Aggregating: Aggregation lets you combine multiple downstream calls into a single response.
// • Request transformations: Ocelot can manipulate both the incoming request before it’s
// sent downstream and the outgoing response before it’s returned to the client.
// Backend for Frontend pattern
// As microservices grow and serve diverse clients, such as mobile apps, web applications, and
// third-party integrations, a single, generic API may not effectively meet every consumer’s specific
// needs. This is where the BFF pattern becomes a crucial design strategy. The BFF pattern proposes
// creating separate backend services explicitly tailored to the needs of different frontend clients. Instead of a universal API that forces clients to adapt to a one-size-fits-all contract, each frontend
// application interacts with a dedicated BFF service, designed around its unique requirements.
// Microservices naturally promote the separation of concerns at the business and domain levels.
// However, when different frontends must consume these services, several challenges arise:
// • Over-fetching and under-fetching: Tailor BFF APIs to deliver only the data each frontend
// requires, reducing bandwidth and parsing complexity
// • UI-specific aggregations: BFFs orchestrate multiple microservice calls, aggregating and
// formatting data for the client in the optimal structure
// • Authentication complexity: Centralized session management and token handling inside
// the BFF, simplifying the frontend
// • Frontend-driven business logic leakage: Encapsulate UI-specific adaptations in the BFF
// instead of polluting microservices or the client app
// • Versioning and change management: Independently evolve BFFs per frontend, minimizing impact across unrelated consumers
// The BFF pattern enables us to provide a service-per-device API approach by precisely defining
// our API functionality based on the user experience we aim for a user to have on a particular UI.
// This makes it easier for us to develop, maintain, and adjust our API based on the client’s requirements and simplifies the process of delivering functionality across multiple clients. Figure 11.5
// shows a BFF setup.
// We can use multiple implementations of Ocelot to implement the BFF pattern. Docker is an excellent candidate for hosting multiple Ocelot instances, and we can outline specific configuration
// files per gateway instance. This approach enables us to use a single base instance of the gateway
// implementation while spawning specific instances relative to the required BFF instance.
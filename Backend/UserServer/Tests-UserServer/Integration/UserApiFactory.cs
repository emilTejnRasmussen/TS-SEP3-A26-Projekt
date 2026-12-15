using GrpcClient;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace Tests_UserServer.Integration;

public class UserApiFactory : WebApplicationFactory<Program>
{
    public Mock<IParticipationGrpcClient> ParticipationClient { get; } = new();
    public Mock<IEventGrpcClient> EventClient { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IParticipationGrpcClient>();
            services.AddSingleton(ParticipationClient.Object);
            services.RemoveAll<IEventGrpcClient>();
            services.AddSingleton(EventClient.Object);
        });
    }
}

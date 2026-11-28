using Agent24.Application.Abstractions.Messaging;
using Agent24.Application.Abstractions.Tenancy;
using Agent24.Infrastructure.Core.Messaging;
using Agent24.Infrastructure.Core.Persistence;
using Agent24.Infrastructure.Core.Tenancy;
using Agent24.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Agent24.Infrastructure.Core.Tests;

public class DispatcherTests
{
    public sealed record Echo(string Text) : ICommand<string>;

    public sealed record Fail : ICommand;

    public sealed record Unhandled : ICommand;

    public sealed class EchoHandler : ICommandHandler<Echo, string>
    {
        public ValueTask<Result<string>> Handle(Echo request, CancellationToken cancellationToken) =>
            ValueTask.FromResult(Result.Success(request.Text));
    }

    public sealed class FailHandler : ICommandHandler<Fail>
    {
        public ValueTask<Result> Handle(Fail request, CancellationToken cancellationToken) =>
            ValueTask.FromResult(Result.Failure(Error.Conflict("test.conflit", "Conflit de test")));
    }

    public sealed class Recorder
    {
        public List<string> Events { get; } = [];
    }

    public sealed class FirstBehavior<TRequest, TResponse>(Recorder recorder) : IPipelineBehavior<TRequest, TResponse>
        where TRequest : IRequest<TResponse>
    {
        public async ValueTask<TResponse> Handle(
            TRequest request,
            RequestHandlerDelegate<TResponse> next,
            CancellationToken cancellationToken)
        {
            recorder.Events.Add("first:avant");
            var response = await next();
            recorder.Events.Add("first:après");
            return response;
        }
    }

    public sealed class SecondBehavior<TRequest, TResponse>(Recorder recorder) : IPipelineBehavior<TRequest, TResponse>
        where TRequest : IRequest<TResponse>
    {
        public async ValueTask<TResponse> Handle(
            TRequest request,
            RequestHandlerDelegate<TResponse> next,
            CancellationToken cancellationToken)
        {
            recorder.Events.Add("second:avant");
            var response = await next();
            recorder.Events.Add("second:après");
            return response;
        }
    }

    private static ServiceProvider Build(Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMultiTenancy(); // Fournit ITenantContext / TenantContext requis par TenantResolutionBehavior
        services.AddDispatcher(typeof(DispatcherTests).Assembly);
        configure?.Invoke(services);
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task Execute_le_handler_et_retourne_son_resultat()
    {
        using var provider = Build();
        var sender = provider.GetRequiredService<ISender>();

        var result = await sender.Send(new Echo("bonjour"));

        Assert.True(result.IsSuccess);
        Assert.Equal("bonjour", result.Value);
    }

    [Fact]
    public async Task Retourne_un_echec_metier_sans_exception()
    {
        using var provider = Build();
        var sender = provider.GetRequiredService<ISender>();

        var result = await sender.Send(new Fail());

        Assert.True(result.IsFailure);
        Assert.Equal("test.conflit", result.Error.Code);
        Assert.Equal(ErrorType.Conflict, result.Error.Type);
    }

    [Fact]
    public async Task Le_premier_behavior_enregistre_est_le_plus_externe()
    {
        var recorder = new Recorder();
        using var provider = Build(services =>
        {
            services.AddSingleton(recorder);
            services.AddScoped(typeof(IPipelineBehavior<,>), typeof(FirstBehavior<,>));
            services.AddScoped(typeof(IPipelineBehavior<,>), typeof(SecondBehavior<,>));
        });
        var sender = provider.GetRequiredService<ISender>();

        await sender.Send(new Echo("x"));

        Assert.Equal(
            ["first:avant", "second:avant", "second:après", "first:après"],
            recorder.Events);
    }

    [Fact]
    public async Task Les_behaviors_par_defaut_n_alterent_pas_le_resultat()
    {
        using var provider = Build(services => services.AddDispatcherBehaviors());
        using var scope = provider.CreateScope();
        var scoped = scope.ServiceProvider;

        var tenantContext = scoped.GetRequiredService<TenantContext>();
        tenantContext.SetTenant(Guid.NewGuid());

        var sender = scoped.GetRequiredService<ISender>();

        var ok = await sender.Send(new Echo("ok"));
        var ko = await sender.Send(new Fail());

        Assert.Equal("ok", ok.Value);
        Assert.True(ko.IsFailure);
    }

    [Fact]
    public async Task Leve_une_exception_claire_si_aucun_handler_n_est_enregistre()
    {
        using var provider = Build();
        var sender = provider.GetRequiredService<ISender>();

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await sender.Send(new Unhandled()));
    }
}

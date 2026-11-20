using AuthService.Core.Features.Accounts.Commands;
using AuthService.Domain.Models;
using Godleback.Shared.Core.Extensions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AuthService.Core;

public static class DependencyInjectionExtensions
{
    public static IServiceCollection AddCore(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHandlersAndValidators(typeof(DependencyInjectionExtensions).Assembly);
        services.AddScoped<AccountCreator>();
        services.AddScoped<IPasswordHasher<Account>, PasswordHasher<Account>>();
        services.AddSingleton(TimeProvider.System);
        return services;
    }
}

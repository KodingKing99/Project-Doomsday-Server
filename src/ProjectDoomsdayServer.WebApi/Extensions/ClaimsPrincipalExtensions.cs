using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ProjectDoomsdayServer.WebApi.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static string GetUserId(this ClaimsPrincipal claimsPrincipal)
    {
        var userId = claimsPrincipal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new InvalidOperationException(
                "Authenticated principal has no 'sub' claim. Check the authentication scheme configuration."
            );
        }
        return userId;
    }
}

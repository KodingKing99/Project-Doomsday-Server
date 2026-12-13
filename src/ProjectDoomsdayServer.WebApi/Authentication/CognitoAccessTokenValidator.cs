using System.Security.Claims;

namespace ProjectDoomsdayServer.WebApi.Authentication;

public static class CognitoAccessTokenValidator
{
    public const string NotAccessTokenFailure = "Only access tokens are accepted.";
    public const string WrongClientFailure = "Token was not issued for this app client.";

    public static string? GetFailureReason(ClaimsPrincipal? principal, string? expectedClientId)
    {
        var tokenUse = principal?.FindFirstValue("token_use");
        if (!string.Equals(tokenUse, "access", StringComparison.Ordinal))
        {
            return NotAccessTokenFailure;
        }

        var clientId = principal?.FindFirstValue("client_id");
        if (!string.Equals(clientId, expectedClientId, StringComparison.Ordinal))
        {
            return WrongClientFailure;
        }

        return null;
    }
}

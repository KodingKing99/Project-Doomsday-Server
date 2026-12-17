namespace ProjectDoomsdayServer.ApiTests.TestSupport;

public static class TestConstants
{
    public const string PlainTextContentType = "text/plain";
    public const string ImageJpegContentType = "image/jpeg";
    public const string OctetStreamContentType = "application/octet-stream";
    public const string DefaultTestFileName = "test.txt";
    public const string ReceiptFileName = "receipt.jpg";
    public const string UserA = "user-a";
    public const string UserB = "user-b";
    public const string DevelopmentEnvironment = "Development";
    public const string ProductionEnvironment = "Production";
    public const string AuthenticationEnabledKey = "Authentication:Enabled";
    public const string AuthorityKey = "Authentication:Cognito:Authority";
    public const string AudienceKey = "Authentication:Cognito:Audience";
    public const string FakeAuthority = "https://cognito-idp.example.test/pool";
    public const string FakeAudience = "fake-client-id";
    public const string HealthRoute = "/health";
    public const string SwaggerJsonRoute = "/swagger/v1/swagger.json";
    public const string SwaggerUiRoute = "/swagger/index.html";
}

namespace SmartMeter.Contracts;

public static class ErrorCodes
{
    public const string AuthFailed = "AUTH_FAILED";
    public const string NotAuthorized =  "NOT_AUTHORISED";
    public const string MalformedMessage =  "MALFORMED_MESSAGE";
    public const string UnknownTopic = "UNKNOWN_TOPIC";
    public const string StaleRegister = "STALE_REGISTER";
    public const string Internal = "INTERNAL";
    public const string ServerShutdown = "SERVER_SHUTDOWN";
}
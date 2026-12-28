namespace Harrys.Api.Common.Security;

public static class AuthPolicyNames
{
    public const string AdminOnly = "AdminOnly";
    public const string ClienteOnly = "ClienteOnly";
    public const string AuthenticatedUser = "AuthenticatedUser";
    public const string SessionAllowRestricted = "SessionAllowRestricted";
}

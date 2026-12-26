namespace Harrys.Api.Common.Idempotency;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class RequireIdempotencyAttribute : Attribute;

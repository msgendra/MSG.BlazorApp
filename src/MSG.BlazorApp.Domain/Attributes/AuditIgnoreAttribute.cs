namespace MSG.BlazorApp.Domain.Attributes;

[AttributeUsage(AttributeTargets.Property)]
public sealed class AuditIgnoreAttribute : Attribute { }

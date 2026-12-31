namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed record TestEnrolment(string Secret, IReadOnlyList<string> RecoveryCodes);

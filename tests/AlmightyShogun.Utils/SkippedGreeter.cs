namespace AlmightyShogun.Utils.Tests;

[SkipAutoRegistration]
public class SkippedGreeter : IGreeter
{
    public string Greet() => "Skipped";
}

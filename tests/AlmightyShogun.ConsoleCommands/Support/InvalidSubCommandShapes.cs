namespace AlmightyShogun.ConsoleCommands.Tests;

// Emitted commands that break one sub-command rule each, so registration, discovery and the base constructor can be
// checked against the same shapes.
public static class InvalidSubCommandShapes
{
    public static DynamicCommand Create(string typeName) => typeName switch
    {
        "EmptyCommand" => new DynamicCommand(typeName, "empty") { HasHandler = false },
        "RepeatedNameCommand" => new DynamicCommand(typeName, "repeated")
        {
            SubCommands = [new DynamicSubCommand("MapAsync", "map") { Aliases = ["MAP"] }]
        },
        "UnbindableCommand" => new DynamicCommand(typeName, "unbindable")
        {
            SubCommands = [new DynamicSubCommand("MapAsync", "map") { Parameters = [new DynamicParameter("stream", typeof(Stream))] }]
        },
        "SpacedExampleCommand" => new DynamicCommand(typeName, "spaced")
        {
            SubCommands =
            [
                new DynamicSubCommand("MapAsync", "map") { Example = ["two words"], Parameters = [new DynamicParameter("text", typeof(string))] }
            ]
        },
        "ClassExampleCommand" => new DynamicCommand(typeName, "classexample")
        {
            HasHandler = false,
            Example = ["map"],
            SubCommands = [new DynamicSubCommand("MapAsync", "map")]
        },
        _ => throw new ArgumentOutOfRangeException(nameof(typeName), typeName, "No invalid shape has this type name.")
    };
}

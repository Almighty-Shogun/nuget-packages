using System.Reflection;
using AlmightyShogun.Utils;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

namespace AlmightyShogun.ConsoleCommands.Tests;

// Emits command types into an assembly of their own, so a scan sees exactly these commands and no other fixture.
public static class DynamicCommandAssembly
{
    public static Type CreateType(DynamicCommand command) => Create(command).GetTypes().Single();

    public static Assembly Create(params DynamicCommand[] commands)
    {
        AssemblyBuilder assembly = AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName($"DynamicCommands{Guid.NewGuid():N}"),
            AssemblyBuilderAccess.Run
        );

        ModuleBuilder module = assembly.DefineDynamicModule("DynamicCommands");

        foreach (DynamicCommand command in commands)
        {
            Define(module, command);
        }

        return assembly;
    }

    private static void Define(ModuleBuilder module, DynamicCommand command)
    {
        TypeAttributes attributes = TypeAttributes.Public | TypeAttributes.Class
                                    | (command.IsAbstract ? TypeAttributes.Abstract : TypeAttributes.Sealed);

        TypeBuilder type = module.DefineType(command.TypeName, attributes, typeof(ConsoleCommandBase));

        if (command.IsGeneric)
        {
            type.DefineGenericParameters("T");
        }

        type.SetCustomAttribute(new CustomAttributeBuilder(
            typeof(ConsoleCommandAttribute).GetConstructor([typeof(string), typeof(string), typeof(bool)])!,
            [command.Name, null, false],
            [typeof(ConsoleCommandAttribute).GetProperty(nameof(ConsoleCommandAttribute.ArgumentParsing))!],
            [command.ArgumentParsing]
        ));

        if (command.Aliases.Length > 0)
        {
            type.SetCustomAttribute(Attribute<AliasAttribute>([typeof(string[])], [command.Aliases]));
        }

        if (command.Example is not null || command.DeclaresNullExample)
        {
            type.SetCustomAttribute(Attribute<ExampleAttribute>([typeof(object[])], [command.Example]));
        }

        if (command.SkipRegistration)
        {
            type.SetCustomAttribute(Attribute<SkipAutoRegistrationAttribute>([], []));
        }

        DefineConstructor(type);

        if (command.HasHandler)
        {
            DefineMethod(type, "ExecuteAsync", command.Parameters);
        }

        foreach (DynamicSubCommand subCommand in command.SubCommands)
        {
            DefineSubCommand(type, subCommand);
        }

        type.CreateType();
    }

    private static void DefineConstructor(TypeBuilder type)
    {
        ConstructorInfo baseConstructor = typeof(ConsoleCommandBase).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, Type.EmptyTypes)!;
        ConstructorBuilder constructor = type.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, Type.EmptyTypes);

        ILGenerator generator = constructor.GetILGenerator();

        generator.Emit(OpCodes.Ldarg_0);
        generator.Emit(OpCodes.Call, baseConstructor);
        generator.Emit(OpCodes.Ret);
    }

    private static void DefineSubCommand(TypeBuilder type, DynamicSubCommand subCommand)
    {
        MethodBuilder method = DefineMethod(type, subCommand.MethodName, subCommand.Parameters);

        method.SetCustomAttribute(Attribute<ConsoleSubCommandAttribute>(
            [typeof(string), typeof(string), typeof(bool)],
            [subCommand.Name, subCommand.Description, false]
        ));

        if (subCommand.Aliases.Length > 0)
        {
            method.SetCustomAttribute(Attribute<AliasAttribute>([typeof(string[])], [subCommand.Aliases]));
        }

        if (subCommand.Example is not null)
        {
            method.SetCustomAttribute(Attribute<ExampleAttribute>([typeof(object[])], [subCommand.Example]));
        }
    }

    private static MethodBuilder DefineMethod(TypeBuilder type, string name, DynamicParameter[] parameters)
    {
        MethodBuilder method = type.DefineMethod(
            name,
            MethodAttributes.Public,
            typeof(Task),
            [.. parameters.Select(parameter => parameter.Type)]
        );

        for (var index = 0; index < parameters.Length; index++)
        {
            DynamicParameter parameter = parameters[index];
            ParameterBuilder builder = method.DefineParameter(index + 1, ParameterAttributes.None, parameter.Name);

            if (!parameter.IsParams) continue;

            builder.SetCustomAttribute(parameter.Type.IsArray
                ? Attribute<ParamArrayAttribute>([], [])
                : Attribute<ParamCollectionAttribute>([], []));
        }

        ILGenerator generator = method.GetILGenerator();

        generator.Emit(OpCodes.Call, typeof(Task).GetProperty(nameof(Task.CompletedTask))!.GetMethod!);
        generator.Emit(OpCodes.Ret);

        return method;
    }

    private static CustomAttributeBuilder Attribute<TAttribute>(Type[] parameterTypes, object?[] arguments)
        where TAttribute : Attribute
        => new(typeof(TAttribute).GetConstructor(parameterTypes)!, arguments);
}

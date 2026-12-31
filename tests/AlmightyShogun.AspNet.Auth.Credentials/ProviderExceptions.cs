using System.Reflection;
using System.Data.Common;
using System.Reflection.Emit;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

// Builds the exception types of database providers at run time, in the namespaces the package recognises a provider by, since a
// test file declares only the test namespace and the tests reference no provider but SQLite.
public static class ProviderExceptions
{
    private static readonly Lock _lock = new();

    private static readonly Dictionary<string, Type> _types = [];

    private static readonly ModuleBuilder _module = AssemblyBuilder
        .DefineDynamicAssembly(new AssemblyName("ProviderExceptions"), AssemblyBuilderAccess.Run)
        .DefineDynamicModule("ProviderExceptions");

    // An exception of the type with the full name whose int property of the given name, as Number on SqlException, returns number.
    public static DbException WithNumber(string typeName, string propertyName, int number)
        => Create(typeName, propertyName, typeof(int), number, 0);

    // An exception of the type with the full name whose enum property of the given name, as ErrorCode on MySqlConnector's
    // MySqlException, returns number.
    public static DbException WithEnumCode(string typeName, string propertyName, int number)
    {
        string enumName = $"{typeName}Code";
        Type enumType = GetOrBuild(enumName, () => _module.DefineEnum(enumName, TypeAttributes.Public, typeof(int)).CreateType());

        return Create(typeName, propertyName, enumType, Enum.ToObject(enumType, number), 0);
    }

    // An exception of the type with the full name that declares no error number; errorCode is the HRESULT DbException keeps.
    public static DbException WithoutNumber(string typeName, int errorCode) => Create(typeName, null, typeof(int), 0, errorCode);

    private static DbException Create(string typeName, string? propertyName, Type propertyType, object value, int errorCode)
    {
        // One module defines a name once, so each type name stands for one shape across the tests.
        Type type = GetOrBuild(typeName, () => Build(typeName, propertyName, propertyType));

        return (DbException)Activator.CreateInstance(type, "An injected provider failure.", errorCode, value)!;
    }

    private static Type GetOrBuild(string key, Func<Type> build)
    {
        lock (_lock)
        {
            if (!_types.TryGetValue(key, out Type? type))
            {
                type = build();
                _types[key] = type;
            }

            return type;
        }
    }

    private static Type Build(string typeName, string? propertyName, Type propertyType)
    {
        TypeBuilder type = _module.DefineType(typeName, TypeAttributes.Public | TypeAttributes.Sealed, typeof(DbException));
        FieldBuilder field = type.DefineField("_value", propertyType, FieldAttributes.Private | FieldAttributes.InitOnly);
        ConstructorInfo baseConstructor = typeof(DbException).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic,
            [typeof(string), typeof(int)]
        )!;

        ConstructorBuilder constructor = type.DefineConstructor(
            MethodAttributes.Public,
            CallingConventions.Standard,
            [typeof(string), typeof(int), propertyType]
        );
        ILGenerator constructorBody = constructor.GetILGenerator();

        constructorBody.Emit(OpCodes.Ldarg_0);
        constructorBody.Emit(OpCodes.Ldarg_1);
        constructorBody.Emit(OpCodes.Ldarg_2);
        constructorBody.Emit(OpCodes.Call, baseConstructor);
        constructorBody.Emit(OpCodes.Ldarg_0);
        constructorBody.Emit(OpCodes.Ldarg_3);
        constructorBody.Emit(OpCodes.Stfld, field);
        constructorBody.Emit(OpCodes.Ret);

        if (propertyName is not null)
        {
            MethodBuilder getter = type.DefineMethod(
                $"get_{propertyName}",
                MethodAttributes.Public | MethodAttributes.SpecialName | MethodAttributes.HideBySig,
                propertyType,
                Type.EmptyTypes
            );
            ILGenerator getterBody = getter.GetILGenerator();

            getterBody.Emit(OpCodes.Ldarg_0);
            getterBody.Emit(OpCodes.Ldfld, field);
            getterBody.Emit(OpCodes.Ret);

            type.DefineProperty(propertyName, PropertyAttributes.None, propertyType, null).SetGetMethod(getter);
        }

        return type.CreateType();
    }
}

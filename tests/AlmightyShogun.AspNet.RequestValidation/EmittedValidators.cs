using System.Reflection;
using System.Reflection.Emit;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// Builds validator types at run time, so the broken ones a registry must refuse never sit in the test assembly, which
// AddAspNetValidation() scans.
public static class EmittedValidators
{
    private static readonly ModuleBuilder _module = AssemblyBuilder
        .DefineDynamicAssembly(new AssemblyName("EmittedValidators"), AssemblyBuilderAccess.Run)
        .DefineDynamicModule("EmittedValidators");

    private static readonly Lock _gate = new();

    // A validator with no rules; with a constructor parameter, it has no public parameterless constructor.
    public static Type Create<TRequest>(string name, bool withConstructorParameter = false) where TRequest : class
    {
        Type baseType = typeof(Validator<TRequest>);

        lock (_gate)
        {
            TypeBuilder type = _module.DefineType(
                $"{name}{Guid.NewGuid():N}",
                TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.Class,
                baseType
            );

            ConstructorInfo baseConstructor = baseType.GetConstructor(
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
                Type.EmptyTypes
            )!;

            ConstructorBuilder constructor = type.DefineConstructor(
                MethodAttributes.Public,
                CallingConventions.Standard,
                withConstructorParameter ? [typeof(int)] : Type.EmptyTypes
            );

            ILGenerator constructorBody = constructor.GetILGenerator();

            constructorBody.Emit(OpCodes.Ldarg_0);
            constructorBody.Emit(OpCodes.Call, baseConstructor);
            constructorBody.Emit(OpCodes.Ret);

            MethodBuilder rules = type.DefineMethod(
                "Rules",
                MethodAttributes.Family | MethodAttributes.Virtual | MethodAttributes.HideBySig,
                typeof(void),
                Type.EmptyTypes
            );

            rules.GetILGenerator().Emit(OpCodes.Ret);

            return type.CreateType();
        }
    }
}

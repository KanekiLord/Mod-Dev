using System.Reflection;
using System.Reflection.Emit;

namespace KGC.UnitTests.Architecture;

/// <summary>Chamada encontrada no IL: método chamador, método chamado e constantes inteiras empilhadas antes dela.</summary>
public sealed record IlCall(MethodBase Caller, MethodBase Callee, IReadOnlyList<long> PrecedingConstants);

/// <summary>
/// Decodificador mínimo de IL (tabela de opcodes do runtime) para provas estruturais: quem chama cada método e com quais
/// constantes. Não interpreta fluxo; as constantes são as empilhadas desde a chamada anterior no mesmo método.
/// </summary>
public static class IlCallScanner
{
    private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null)!)
        .ToDictionary(o => o.Value);

    public static IReadOnlyList<IlCall> Scan(Assembly assembly)
    {
        var calls = new List<IlCall>();
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        foreach (var type in assembly.GetTypes())
        {
            foreach (var method in type.GetMethods(all).Cast<MethodBase>().Concat(type.GetConstructors(all)))
            {
                var il = method.GetMethodBody()?.GetILAsByteArray();
                if (il is not null)
                {
                    calls.AddRange(ScanBody(method, il));
                }
            }
        }

        return calls;
    }

    private static List<IlCall> ScanBody(MethodBase method, byte[] il)
    {
        var calls = new List<IlCall>();
        var constants = new List<long>();
        var i = 0;
        while (i < il.Length)
        {
            short value = il[i] == 0xFE ? (short)(0xFE00 | il[i + 1]) : il[i];
            i += il[i] == 0xFE ? 2 : 1;
            var op = OpCodesByValue[value];
            var operandStart = i;
            i += OperandSize(op.OperandType, il, i);

            if (TryConstant(op, il, operandStart, out var constant))
            {
                constants.Add(constant);
            }
            else if (op.OperandType == OperandType.InlineMethod && (op == OpCodes.Call || op == OpCodes.Callvirt || op == OpCodes.Newobj))
            {
                var token = BitConverter.ToInt32(il, operandStart);
                var callee = method.Module.ResolveMethod(token, method.DeclaringType?.GetGenericArguments(), method.IsGenericMethod ? method.GetGenericArguments() : null);
                if (callee is not null)
                {
                    calls.Add(new IlCall(method, callee, [.. constants]));
                }

                constants.Clear();
            }
        }

        return calls;
    }

    private static bool TryConstant(OpCode op, byte[] il, int operand, out long value)
    {
        value = op.Value switch
        {
            _ when op == OpCodes.Ldc_I4_M1 => -1,
            _ when op == OpCodes.Ldc_I4_0 => 0,
            _ when op == OpCodes.Ldc_I4_1 => 1,
            _ when op == OpCodes.Ldc_I4_2 => 2,
            _ when op == OpCodes.Ldc_I4_3 => 3,
            _ when op == OpCodes.Ldc_I4_4 => 4,
            _ when op == OpCodes.Ldc_I4_5 => 5,
            _ when op == OpCodes.Ldc_I4_6 => 6,
            _ when op == OpCodes.Ldc_I4_7 => 7,
            _ when op == OpCodes.Ldc_I4_8 => 8,
            _ when op == OpCodes.Ldc_I4_S => (sbyte)il[operand],
            _ when op == OpCodes.Ldc_I4 => BitConverter.ToInt32(il, operand),
            _ when op == OpCodes.Ldc_I8 => BitConverter.ToInt64(il, operand),
            _ => long.MinValue,
        };
        return value != long.MinValue;
    }

    private static int OperandSize(OperandType type, byte[] il, int at) => type switch
    {
        OperandType.InlineNone => 0,
        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
        OperandType.InlineVar => 2,
        OperandType.InlineI8 or OperandType.InlineR => 8,
        OperandType.InlineSwitch => 4 + (4 * BitConverter.ToInt32(il, at)),
        _ => 4,
    };
}

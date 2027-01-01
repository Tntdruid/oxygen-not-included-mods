using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace LagMeter
{
    /// <summary>Puts the clock at the start and at every way out of a method.</summary>
    public static class Hooks
    {
        /// <summary>Null while nothing is measured: then a hooked method only pays for looking here.</summary>
        public static volatile Meter Active;

        private static readonly Dictionary<MethodBase, int> ids = new Dictionary<MethodBase, int>();
        private static readonly MethodInfo enter = AccessTools.Method(typeof(Hooks), nameof(Enter)), exit = AccessTools.Method(typeof(Hooks), nameof(Exit));

        public static void Enter(int id) => Active?.Enter(id);
        public static void Exit(int id) => Active?.Exit(id);

        /// <summary>Has a body of its own that can be rewritten.</summary>
        public static bool Possible(MethodBase method) => method is MethodInfo && !method.IsAbstract && !method.ContainsGenericParameters
            && !method.IsGenericMethod && method.DeclaringType != null && !method.DeclaringType.IsGenericType && method.GetMethodBody() != null;

        /// <summary>Gives false for a method that has the clock already.</summary>
        public static bool Add(Harmony harmony, MethodBase method, int id)
        {
            if (ids.ContainsKey(method)) return false;
            ids[method] = id;
            harmony.Patch(method, transpiler: new HarmonyMethod(typeof(Hooks), nameof(Rewrite)) { priority = Priority.Last });
            return true;
        }

        public static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> code, MethodBase original)
        {
            int id = ids[original];
            yield return new CodeInstruction(OpCodes.Ldc_I4, id);
            yield return new CodeInstruction(OpCodes.Call, enter);
            foreach (CodeInstruction instruction in code)
            {
                if (instruction.opcode == OpCodes.Ret)
                {
                    // Jumps to the return must go by the clock.
                    yield return new CodeInstruction(OpCodes.Ldc_I4, id).MoveLabelsFrom(instruction).MoveBlocksFrom(instruction);
                    yield return new CodeInstruction(OpCodes.Call, exit);
                }
                yield return instruction;
            }
        }
    }
}

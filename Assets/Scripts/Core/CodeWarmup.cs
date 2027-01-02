using System;
using System.Reflection;
using UnityEngine;

namespace Breach.Core
{
    // Each method is compiled the first time it is called. The first door kicked in after launch called
    // a hundred new ones in a single frame, which was long enough to miss it. Doing all of them while the
    // game loads costs a moment nobody sees. Nothing is run, only compiled.
    public static class CodeWarmup
    {
        private const BindingFlags Own = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
                                         BindingFlags.Static | BindingFlags.DeclaredOnly;

#if !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            Compile(typeof(CodeWarmup).Assembly.GetTypes());
        }
#endif

        // Returns the number of methods made ready.
        public static int Compile(params Type[] types)
        {
            int ready = 0;
            for (int i = 0; i < types.Length; i++)
            {
                foreach (MethodInfo method in types[i].GetMethods(Own))
                {
                    ready += Compile(method);
                }

                foreach (ConstructorInfo constructor in types[i].GetConstructors(Own))
                {
                    ready += Compile(constructor);
                }
            }

            return ready;
        }

        private static int Compile(MethodBase method)
        {
            if (method.IsAbstract || method.ContainsGenericParameters)
            {
                return 0;
            }

            try
            {
                method.MethodHandle.GetFunctionPointer();
                return 1;
            }
            catch (Exception)
            {
                // This only saves time: whatever cannot be compiled ahead is compiled when it is called.
                return 0;
            }
        }
    }
}

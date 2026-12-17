using System;
using System.Globalization;
using System.Reflection;

namespace Forecaster
{
    /// <summary>
    /// IL2CPP reflection shim. In BepInEx's interop assemblies every game field is a property of the
    /// same name, so AccessTools.Field / Type.GetField return null for them. These return a
    /// FieldInfo either way: the real field when there is one (managed types, our own), otherwise
    /// a FieldInfo backed by the interop property, so GetValue/SetValue/FieldType work unchanged.
    /// (It cannot back Harmony's FieldRefAccess, which needs a real field.)
    /// </summary>
    internal static class Il2CppFields
    {
        private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        /// <summary>AccessTools.Field: searches the type and its bases.</summary>
        public static FieldInfo Field(Type type, string name)
        {
            for (Type t = type; t != null; t = t.BaseType)
            {
                FieldInfo f = Declared(t, name);
                if (f != null)
                {
                    return f;
                }
            }
            return null;
        }

        /// <summary>AccessTools.DeclaredField: this type only.</summary>
        public static FieldInfo DeclaredField(Type type, string name) => type == null ? null : Declared(type, name);

        /// <summary>Type.GetField(name, flags).</summary>
        public static FieldInfo GetField(Type type, string name, BindingFlags flags)
        {
            if (type == null)
            {
                return null;
            }
            FieldInfo f = type.GetField(name, flags);
            if (f != null)
            {
                return f;
            }
            PropertyInfo p = type.GetProperty(name, flags);
            return p != null && p.GetIndexParameters().Length == 0 ? new PropertyBackedField(p) : null;
        }

        private static FieldInfo Declared(Type t, string name)
        {
            FieldInfo f = t.GetField(name, All | BindingFlags.DeclaredOnly);
            if (f != null && !f.Name.StartsWith("NativeFieldInfoPtr_", StringComparison.Ordinal))
            {
                return f;
            }
            PropertyInfo p = t.GetProperty(name, All | BindingFlags.DeclaredOnly);
            return p != null && p.GetIndexParameters().Length == 0 ? new PropertyBackedField(p) : null;
        }

        private sealed class PropertyBackedField : FieldInfo
        {
            private readonly PropertyInfo _p;

            public PropertyBackedField(PropertyInfo p)
            {
                _p = p;
            }

            public override string Name => _p.Name;
            public override Type DeclaringType => _p.DeclaringType;
            public override Type ReflectedType => _p.ReflectedType;
            public override Type FieldType => _p.PropertyType;

            public override FieldAttributes Attributes
            {
                get
                {
                    MethodInfo m = _p.GetMethod ?? _p.SetMethod;
                    FieldAttributes a = m != null && m.IsPublic ? FieldAttributes.Public : FieldAttributes.Private;
                    if (m != null && m.IsStatic)
                    {
                        a |= FieldAttributes.Static;
                    }
                    if (_p.SetMethod == null)
                    {
                        a |= FieldAttributes.InitOnly;
                    }
                    return a;
                }
            }

            public override RuntimeFieldHandle FieldHandle => throw new NotSupportedException("Property-backed field: " + Name);

            public override object GetValue(object obj) => _p.GetValue(obj, null);

            public override void SetValue(object obj, object value, BindingFlags invokeAttr, Binder binder, CultureInfo culture)
            {
                _p.SetValue(obj, value, invokeAttr, binder, null, culture);
            }

            public override object[] GetCustomAttributes(bool inherit) => _p.GetCustomAttributes(inherit);
            public override object[] GetCustomAttributes(Type attributeType, bool inherit) => _p.GetCustomAttributes(attributeType, inherit);
            public override bool IsDefined(Type attributeType, bool inherit) => _p.IsDefined(attributeType, inherit);
        }
    }
}

namespace Forecaster
{
    internal static class Il2CppObjectExtensions
    {
        /// <summary>
        /// TryCast for values typed as object (reflection results): an interop object is cast by the
        /// IL2CPP runtime, anything else with a plain 'as'. An Il2CppObjectBase's own TryCast wins
        /// over this wherever the static type is known.
        /// </summary>
        public static T TryCast<T>(this object value) where T : class
        {
            return value is Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase o ? o.TryCast<T>() : value as T;
        }
    }
}

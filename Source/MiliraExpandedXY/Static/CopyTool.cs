
using System;
using System.Reflection;


namespace MiliraExpandedXY;
public static class CopyTool
{
    public static T ShallowClone<T>(this T source, bool includeNonPublic = false)
        where T : class, new()
    {
        if (source == null) return null;

        Type type = source.GetType();
        
        BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
        if (includeNonPublic)
            flags |= BindingFlags.NonPublic;


        T clone = Activator.CreateInstance(type) as T;


        foreach (FieldInfo field in type.GetFields(flags))
        {
            object value = field.GetValue(source);
            field.SetValue(clone, value);
        }

        return clone;
    }
}

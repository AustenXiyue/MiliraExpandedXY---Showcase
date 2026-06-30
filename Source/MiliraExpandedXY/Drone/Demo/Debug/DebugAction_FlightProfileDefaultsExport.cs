using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using LudeonTK;
using MiliraExpandedXY.Drone.Core;
using RimWorld;
using Verse;

namespace MiliraExpandedXY.Drone.Demo;

public static class DebugAction_FlightProfileDefaultsExport
{
    [DebugAction(
        "MiliraExpandedXY",
        "Export live drone flight profiles as C# defaults",
        allowedGameStates = AllowedGameStates.Playing,
        category = "MiliraExpandedXY",
        actionType = DebugActionType.Action
    )]
    private static void ExportLiveDroneFlightProfilesAsCSharpDefaults()
    {
        try
        {
            ProfileTestSettingStorage.LoadOrCreate();

            string saveFolder = GenFilePaths.SaveDataFolderPath;
            if (string.IsNullOrEmpty(saveFolder))
            {
                Messages.Message(
                    "MEXY: save data folder is unavailable for flight profile export.",
                    MessageTypeDefOf.RejectInput,
                    false
                );
                return;
            }

            string folder = global::System.IO.Path.Combine(saveFolder, "MiliraExpandedXY");
            Directory.CreateDirectory(folder);
            string path = global::System.IO.Path.Combine(
                folder,
                $"ProfileDefaultsExport_{DateTime.Now:yyyyMMdd_HHmmss}.cs.txt"
            );

            StringBuilder sb = new();
            sb.AppendLine("// Generated from ProfileTestSettingStorage live profiles.");
            sb.AppendLine("// Copy these method bodies into FlightKinematicsProfile's static template region as needed.");
            sb.AppendLine("// This file is an export only; generating it does not change XML, live profiles, or source defaults.");
            sb.AppendLine();

            PropertyInfo[] properties = typeof(FlightKinematicsProfile)
                .GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .Where(p => p.CanRead && p.CanWrite && p.GetIndexParameters().Length == 0)
                .OrderBy(p => p.Name == nameof(FlightKinematicsProfile.ProfileId) ? 0 : 1)
                .ThenBy(p => p.Name, StringComparer.Ordinal)
                .ToArray();

            AppendProfileInitializer(sb, "CreateDefaultProfileTemplate", ProfileTestSettingStorage.LiveDefault, properties);
            sb.AppendLine();
            AppendProfileInitializer(sb, "CreatePiercingPrepTemplate", ProfileTestSettingStorage.LivePiercingPrep, properties);
            sb.AppendLine();
            AppendProfileInitializer(sb, "CreatePiercingRunTemplate", ProfileTestSettingStorage.LivePiercingRun, properties);

            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);

            Messages.Message(
                $"MEXY: exported live drone flight profile defaults to {path}",
                MessageTypeDefOf.TaskCompletion,
                false
            );
        }
        catch (Exception)
        {
            Messages.Message(
                "MEXY: failed to export live drone flight profile defaults.",
                MessageTypeDefOf.RejectInput,
                false
            );
        }
    }

    private static void AppendProfileInitializer(
        StringBuilder sb,
        string methodName,
        FlightKinematicsProfile profile,
        PropertyInfo[] properties
    )
    {
        sb.AppendLine($"private static FlightKinematicsProfile {methodName}()");
        sb.AppendLine("{");
        sb.AppendLine("    return new FlightKinematicsProfile");
        sb.AppendLine("    {");

        for (int i = 0; i < properties.Length; i++)
        {
            PropertyInfo property = properties[i];
            object value = profile == null ? null : property.GetValue(profile);
            string literal = FormatCodeLiteral(value, property.PropertyType, property.Name);
            sb.AppendLine($"        {property.Name} = {literal},");
        }

        sb.AppendLine("    };");
        sb.AppendLine("}");
    }

    private static string FormatCodeLiteral(object value, Type type, string propertyName)
    {
        if (type == typeof(string))
        {
            return value == null ? "null" : $"\"{EscapeString((string)value)}\"";
        }

        if (type == typeof(bool))
        {
            return value is bool b && b ? "true" : "false";
        }

        if (type == typeof(int))
        {
            return ((int)value).ToString(CultureInfo.InvariantCulture);
        }

        if (type == typeof(float))
        {
            float f = value is float fv ? fv : 0f;
            if (float.IsNaN(f))
            {
                return "float.NaN";
            }

            if (float.IsPositiveInfinity(f))
            {
                return "float.PositiveInfinity";
            }

            if (float.IsNegativeInfinity(f))
            {
                return "float.NegativeInfinity";
            }

            return f.ToString("R", CultureInfo.InvariantCulture) + "f";
        }

        if (type.IsEnum)
        {
            return $"{type.Name}.{value}";
        }

        return $"/* Unsupported {type.FullName} */ default";
    }

    private static string EscapeString(string value)
    {
        return value
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"")
            .Replace("\r", "\\r")
            .Replace("\n", "\\n")
            .Replace("\t", "\\t");
    }
}

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using FEP.Web.Portada;

namespace FEP.Web.Api;

/// <summary>
/// Lectura de las respuestas de fep-api con el nombre del torneo (<c>torneo</c>) listo para pintar: la gestión guarda algunos
/// con entidades HTML («&amp;#128226;CANCELADO») y Razor, al escaparlas, las enseñaba tal cual en los trámites.
/// </summary>
internal static class JsonApi
{
    public static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { NombreDeTorneo } },
    };

    private static void NombreDeTorneo(JsonTypeInfo tipo)
    {
        foreach (var p in tipo.Properties.Where(p => p.PropertyType == typeof(string) && p.Name == "torneo"))
        {
            p.CustomConverter = new SinEntidades();
        }
    }

    private sealed class SinEntidades : JsonConverter<string>
    {
        public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            CompeticionPortada.Texto(reader.GetString());

        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) => writer.WriteStringValue(value);
    }
}

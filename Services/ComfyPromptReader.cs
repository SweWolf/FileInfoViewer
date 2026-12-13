using System.Text.Json;

namespace FileInfoViewer.Services;

/// <summary>
/// Template 1: reads the prompt, negative prompt and seed that ComfyUI stores in a PNG file.
/// The values come from the PNG text chunk "prompt" (node id to {class_type, inputs}). Node ids and
/// class names differ between workflows, so nothing is looked up by id: the sampler node is found by
/// its seed input and its positive/negative links are followed to the text node.
/// Without that chunk the "parameters" chunk is tried (Fooocus, then Automatic1111: see AiParametersReader.cs).
/// History:
///   2026-12-12  The switch of a switch node may be a link to a Boolean node (Ideogram 4.6 workflow: "Magic prompt" on / off); the
///               Ideogram46MagicPrompt node counts as an enhancer (its caption is made at run time, so the typed prompt is shown).
///               Same fix as in SweWolf File Explorer's copy.
///   2026-11-09  A switch node (ComfySwitchNode) whose chosen branch holds the text or number itself, not a link, gives that value
///               (Qwen Image 2.1 workflow: Text Encode > Preview as Text > If/Else Switch with the prompt typed in on_false).
///               A Preview Any node ("source") is passed through when the caller looks for another input name (the Qwen node
///               that holds both texts looks for "prompt" only). Same fix as in SweWolf File Explorer's copy.
/// </summary>
internal static class ComfyPromptReader
{
    private const int MaxDepth = 8;

    // Input names that can hold the text, tried in this order (Text Encode, CLIPTextEncode, string/primitive nodes,
    // and "source" for Preview Any, which only passes its input on)
    private static readonly string[] TextKeys = ["prompt", "text", "string", "value", "source"];
    private static readonly string[] SeedKeys = ["seed", "noise_seed", "value"];

    /// <summary>Notes what the prompt passed through on its way to the sampler.</summary>
    private sealed class Trace
    {
        /// <summary>True when a text-generation (prompt enhancer) node sits in between: the text found is its input, not the final prompt.</summary>
        public bool Enhanced;
    }

    public static TemplateResult Read(string filePath)
    {
        var chunks = new Dictionary<string, string>();
        try { FileInfoCollector.ReadPngTextChunks(filePath, chunks); }
        catch (Exception ex) { return TemplateResult.Fail($"The file could not be read: {ex.Message}"); }

        if (!chunks.TryGetValue("prompt", out var json))
        {
            // Not ComfyUI: the "parameters" chunk of Fooocus (JSON) or Automatic1111 and its relatives
            if (chunks.TryGetValue("parameters", out var parameters)
                && (FooocusReader.Parse(parameters) ?? Automatic1111Reader.Parse(parameters)) is { } found)
                return found;
            return TemplateResult.Fail("No prompt data (ComfyUI, Fooocus or Automatic1111) was found in this file.");
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            return Extract(doc.RootElement);
        }
        catch (JsonException)
        {
            return TemplateResult.Fail("The ComfyUI prompt data in this file is not valid JSON.");
        }
    }

    private static TemplateResult Extract(JsonElement root)
    {
        string? prompt = null, negative = null, seed = null;
        var trace = new Trace();

        if (root.ValueKind == JsonValueKind.Object && FindSampler(root) is { } sampler)
        {
            if (ConditioningNode(root, sampler, negative: false) is { } pos) prompt = ReadText(root, pos, false, 0, trace);
            if (ConditioningNode(root, sampler, negative: true) is { } neg) negative = ReadText(root, neg, true, 0, new Trace());
            seed = ResolveScalar(root, sampler, SeedKeys, 0);
            if (seed == null && sampler.TryGetProperty("noise", out var noiseLink)
                && TryFollow(root, noiseLink, out var noiseNode) && TryInputs(noiseNode, out var noiseInputs))
                seed = ResolveScalar(root, noiseInputs, SeedKeys, 1);
        }

        return new TemplateResult(
        [
            new(trace.Enhanced ? "Prompt (before enhancement)" : "Prompt", prompt, MultiLine: true),
            new("Negative prompt", negative, MultiLine: true),
            new("Seed", seed, MultiLine: false),
        ]);
    }

    /// <summary>Finds the inputs of the sampler node: the first one with a seed and prompt links, else the first with any seed.</summary>
    private static JsonElement? FindSampler(JsonElement root)
    {
        JsonElement? withSeedOnly = null;
        foreach (var node in root.EnumerateObject())
        {
            if (!TryInputs(node.Value, out var inputs)) continue;
            if (!inputs.TryGetProperty("seed", out _) && !inputs.TryGetProperty("noise_seed", out _)
                && !inputs.TryGetProperty("noise", out _)) continue;
            if (inputs.TryGetProperty("positive", out _) || inputs.TryGetProperty("guider", out _)) return inputs;
            withSeedOnly ??= inputs;
        }
        return withSeedOnly;
    }

    /// <summary>Follows the sampler's positive/negative link (or, for guider-based samplers, the guider's) to the conditioning node.</summary>
    private static JsonElement? ConditioningNode(JsonElement root, JsonElement samplerInputs, bool negative)
    {
        string[] keys = negative ? ["negative"] : ["positive", "conditioning"];

        if (samplerInputs.TryGetProperty(negative ? "negative" : "positive", out var link) && TryFollow(root, link, out var node))
            return node;

        if (samplerInputs.TryGetProperty("guider", out var guiderLink) && TryFollow(root, guiderLink, out var guider)
            && TryInputs(guider, out var guiderInputs))
        {
            foreach (var key in keys)
                if (guiderInputs.TryGetProperty(key, out var l) && TryFollow(root, l, out var n))
                    return n;
        }
        return null;
    }

    private static string? ReadText(JsonElement root, JsonElement node, bool negative, int depth, Trace trace)
    {
        if (depth > MaxDepth || !TryInputs(node, out var inputs)) return null;

        // "Zero out" is how a workflow says "no negative prompt" without typing an empty one
        if (node.TryGetProperty("class_type", out var classType) && classType.GetString() == "ConditioningZeroOut")
            return "";

        // A node that holds both texts (Text Encode Qwen Image): which one is wanted depends on the role of the link
        if (inputs.TryGetProperty("negative_prompt", out _))
            return ResolveScalar(root, inputs, [negative ? "negative_prompt" : "prompt"], depth, trace);

        var text = ResolveScalar(root, inputs, TextKeys, depth, trace);
        if (text != null) return text;

        // Pass-through nodes (e.g. FluxGuidance) keep the text one step further back
        if (inputs.TryGetProperty("conditioning", out var link) && TryFollow(root, link, out var next))
            return ReadText(root, next, negative, depth + 1, trace);
        return null;
    }

    /// <summary>Returns the first of <paramref name="keys"/> that has a text or number value, following links to string/primitive nodes.</summary>
    private static string? ResolveScalar(JsonElement root, JsonElement inputs, string[] keys, int depth, Trace? trace = null)
    {
        foreach (var key in keys)
        {
            if (!inputs.TryGetProperty(key, out var value)) continue;
            switch (value.ValueKind)
            {
                case JsonValueKind.String:
                    return value.GetString();
                case JsonValueKind.Number:
                    return value.GetRawText();
                case JsonValueKind.Array when depth < MaxDepth && TryFollow(root, value, out var target):
                    var resolved = ResolveNode(root, target, keys, depth + 1, trace);
                    if (resolved != null) return resolved;
                    break;
            }
        }
        return null;
    }

    /// <summary>Resolves a linked node. A switch node (ComfySwitchNode) passes on only the branch its switch selects.</summary>
    private static string? ResolveNode(JsonElement root, JsonElement node, string[] keys, int depth, Trace? trace)
    {
        if (!TryInputs(node, out var inputs)) return null;

        // A Preview Any node only passes its input on ("source"), whatever input name the caller looks for
        if (inputs.TryGetProperty("source", out _) && !keys.Contains("source")) keys = [.. keys, "source"];

        if (inputs.TryGetProperty("switch", out var on) && on.ValueKind == JsonValueKind.Array
            && depth < MaxDepth && TryFollow(root, on, out var switchNode) && TryInputs(switchNode, out var switchInputs)
            && switchInputs.TryGetProperty("value", out var switchValue))
            on = switchValue;   // the switch is a link to a Boolean node (Ideogram 4.6: Magic prompt on / off)

        if (inputs.TryGetProperty("switch", out _) && on.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            var branch = on.GetBoolean() ? "on_true" : "on_false";
            if (!inputs.TryGetProperty(branch, out var link)) return null;
            // The chosen branch may hold the value itself (typed in the switch) instead of a link to another node
            if (link.ValueKind == JsonValueKind.String) return link.GetString();
            if (link.ValueKind == JsonValueKind.Number) return link.GetRawText();
            return depth < MaxDepth && TryFollow(root, link, out var next)
                ? ResolveNode(root, next, keys, depth + 1, trace)
                : null;
        }

        var result = ResolveScalar(root, inputs, keys, depth, trace);
        if (result != null && trace != null && node.TryGetProperty("class_type", out var classType)
            && classType.GetString() is "TextGenerate" or "Ideogram46MagicPrompt")
            trace.Enhanced = true;
        return result;
    }

    /// <summary>A link in the prompt JSON is ["node id", output index].</summary>
    private static bool TryFollow(JsonElement root, JsonElement link, out JsonElement node)
    {
        node = default;
        if (link.ValueKind != JsonValueKind.Array || link.GetArrayLength() != 2) return false;
        var idElement = link[0];
        var id = idElement.ValueKind == JsonValueKind.String ? idElement.GetString() : idElement.GetRawText();
        return id != null && root.TryGetProperty(id, out node) && node.ValueKind == JsonValueKind.Object;
    }

    private static bool TryInputs(JsonElement node, out JsonElement inputs)
    {
        inputs = default;
        return node.ValueKind == JsonValueKind.Object
            && node.TryGetProperty("inputs", out inputs) && inputs.ValueKind == JsonValueKind.Object;
    }
}

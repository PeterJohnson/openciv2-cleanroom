#!/usr/bin/env python3
"""Emit the explicit OC2CON01 value layout. The checked-in schema is the wire contract.

This reads no assemblies and discovers no new fields. Contract changes require a
schema/version review; gameplay classes alone cannot change the persisted layout.
"""
import argparse
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SCHEMA = ROOT / "docs/content/native-contact-state-schema.json"
TARGET = ROOT / "src/OpenCiv2.Formats/NativeContactStateCodec.Values.cs"


def generate():
    schema = json.loads(SCHEMA.read_text())
    assert schema["format"] == "OC2CON01"
    types = schema["types"]
    primitives = {"int": "I32", "short": "I16", "ulong": "U64", "uint": "U32", "ushort": "U16", "byte": "U8"}

    def typename(n):
        d = types[n]
        if d["kind"] == "list":
            return "OwnedList<" + typename(d["inner"]) + ">"
        if d["kind"] == "nullable":
            return typename(d["inner"]) + "?"
        return n if d["kind"] == "primitive" else "global::" + n

    def identifier(n):
        return n.replace("OpenCiv2.", "").replace(".", "").replace("OwnedList<", "List").replace(">", "").replace("?", "Optional")

    def reference(n):
        d = types[n]
        return n == "string" or d["kind"] in ("list", "abstract") or d["kind"] == "record" and not d["value"]

    def read(n):
        if n in primitives:
            return "input." + primitives[n] + "()"
        if n == "bool":
            return "Flag(ref input)"
        if n == "string":
            return "ReadText(ref input)"
        return "Read" + identifier(n) + "(ref input, limits, depth + 1)"

    def write(n, value):
        if n in primitives:
            return "output." + primitives[n] + "(" + value + ");"
        if n == "bool":
            return "Flag(output, " + value + ");"
        if n == "string":
            return "Text(output, " + value + ");"
        return "Write(output, " + value + ", limits, depth + 1);"

    lines = ["// OC2CON01 layout from docs/content/native-contact-state-schema.json.",
             "// Regenerate with tools/dotnet/generate_contact_codec.py; review schema changes as format changes.",
             "using OpenCiv2.Base;", "using OpenCiv2.IO;", "", "namespace OpenCiv2.Formats;", "",
             "public static partial class NativeContactStateCodec", "{"]
    for n, d in types.items():
        if d["kind"] == "primitive":
            continue
        t = typename(n)
        declared = t + ("?" if reference(n) else "")
        lines += [f"    private static void Write(ByteWriter output, {declared} value, Limits limits, int depth)", "    {", "        limits.Enter(depth);"]
        body = []
        if d["kind"] in ("record", "nullable"):
            if reference(n) or d["kind"] == "nullable":
                body += ["Flag(output, value is not null);", "if (value is null)", "{ return; }"]
            if d["kind"] == "nullable":
                body += [write(d["inner"], "value.Value")]
            else:
                for f in d["fields"]:
                    v = "value." + f["name"]
                    body += [write(f["type"], "Required(" + v + ")" if f["required"] else v)]
        elif d["kind"] == "fixed_array":
            body += [f"for (int i = 0; i < {d['count']}; ++i)",
                     "{ " + write(d["inner"], "value." + d["field"] + "[i]") + " }"]
        elif d["kind"] == "enum":
            body += ["output.I32(unchecked((int)value));"]
        elif d["kind"] == "list":
            item = "Required(item)" if reference(d["inner"]) else "item"
            body += ["Count(output, value?.Count ?? -1);", "if (value is null)", "{ return; }", "foreach (var item in value)", "{ " + write(d["inner"], item) + " }"]
        elif d["kind"] == "abstract":
            body += ["switch (value)", "{", "    case null: output.U8(0); break;"]
            for tag, child in enumerate(d["children"], 1):
                body += [f"    case {typename(child)} item: output.U8({tag}); Write(output, item, limits, depth + 1); break;"]
            body += ["    default: throw new InvalidDataException(\"Unknown contact checkpoint variant\");", "}"]
        lines += ["        " + line for line in body] + ["        Budget(output);", "    }"]
        lines += [f"    private static {declared} Read{identifier(n)}(ref ByteReader input, Limits limits, int depth)", "    {", "        limits.Enter(depth);"]
        body = []
        if d["kind"] in ("record", "nullable"):
            if reference(n) or d["kind"] == "nullable":
                body += ["if (!Flag(ref input))", "{ return null; }"]
            if d["kind"] == "nullable":
                body += ["return " + read(d["inner"]) + ";"]
            else:
                fields = {f["name"]: f for f in d["fields"]}
                def field(f):
                    v = read(f["type"])
                    return "Required(" + v + ")" if f["required"] else v
                args = ",\n    ".join(field(fields[f]) for f in d["constructor"])
                rest = [f for f in d["fields"] if f["name"] not in d["constructor"]]
                body += [("return new " + t + "(" + args + ")" + (";" if not rest else "")).replace("\n", "\n        ")]
                if rest:
                    body += ["{"] + ["    " + f["name"] + " = " + field(f) + "," for f in rest] + ["};"]
        elif d["kind"] == "fixed_array":
            body += ["var value = new " + t + "();", f"for (int i = 0; i < {d['count']}; ++i)",
                     "{ value." + d["field"] + "[i] = " + read(d["inner"]) + "; }", "return value;"]
        elif d["kind"] == "enum":
            underlying = d["underlying"]
            expr = "input.I32()" if underlying == "int" else "unchecked((uint)input.I32())" if underlying == "uint" else "checked((" + underlying + ")input.I32())"
            body += ["return (" + t + ")" + expr + ";"]
        elif d["kind"] == "list":
            body += ["int count = Count(ref input);", "if (count == -1)", "{ return null; }", "var items = new " + typename(d["inner"]) + "[count];", "for (int i = 0; i < count; ++i)"]
            expr = read(d["inner"])
            if reference(d["inner"]):
                expr = "Required(" + expr + ")"
            body += ["{ items[i] = " + expr + "; }", "return new(items);"]
        elif d["kind"] == "abstract":
            body += ["return input.U8() switch", "{", "    0 => null,"]
            for tag, child in enumerate(d["children"], 1):
                body += [f"    {tag} => Required({read(child)}),"]
            body += ["    _ => throw new InvalidDataException(\"Unknown contact checkpoint variant\")", "};"]
        lines += ["        " + line for line in body] + ["    }"]
    return "\n".join(lines + ["}", ""])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    expected = generate()
    if args.check:
        # dotnet format owns whitespace in checked-in C# sources.
        if TARGET.read_text().split() != expected.split():
            raise SystemExit("Contact codec differs from its declared schema")
        print("Contact codec matches its declared OC2CON01 schema.")
    else:
        TARGET.write_text(expected)

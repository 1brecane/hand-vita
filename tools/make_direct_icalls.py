#!/usr/bin/env python3
"""Generates work/radical/runtime/bindings/direct_generated.cpp: engine calls under the names Unity 2021 gives them (a
managed receiver), forwarded to Radical's own implementation of the newer name (a native pointer).
usage: tools/make_direct_icalls.py <work/icalls/icalls-by-user.tsv> <work/radical> [--list]"""
import re, sys, pathlib

need = [l.split("\t")[0] for l in open(sys.argv[1]) if "::" in l]
root = pathlib.Path(sys.argv[2])
out = root / "runtime/bindings/direct_generated.cpp"
impl = {}
def split(s):
    parts, depth, cur = [], 0, ""
    for ch in s:
        if ch in "(<[": depth += 1
        if ch in ")>]": depth -= 1
        if ch == "," and depth == 0: parts.append(cur.strip()); cur = ""
        else: cur += ch
    return [p for p in parts + [cur.strip()] if p]
macro = re.compile(r'RADICAL_ICALL\(\s*"([^"]+)"\s*,\s*([^,]+?)\s*,\s*(\w+)\s*,\s*\(((?:[^()]|\([^()]*\))*)\)\s*\)', re.S)
def expand(t):
    """The calls a file declares through macros of its own (#define X(...) RADICAL_ICALL(...)), written out."""
    made = []
    flat = t.replace("\\\n", " ")
    for d in re.finditer(r"^#define (\w+)\(([^)]*)\)(.*)$", flat, re.M):
        if "RADICAL_ICALL(" not in d[3]: continue
        params = [a.strip() for a in d[2].split(",")]
        for use in re.finditer(r"^" + d[1] + r"\(((?:[^()\"]|\"[^\"]*\"|\([^()]*\))*)\)", flat, re.M):
            args = split_text(use[1])
            if len(args) != len(params): continue
            given = dict(zip(params, args))
            body = re.sub(r"(?<!#)#\s*(\w+)", lambda m: '"%s"' % given.get(m[1], m[1]), d[3])
            body = re.sub(r'"[^"]*"|\w+', lambda m: given.get(m[0], m[0]), body)
            made.append(re.sub(r"\s*##\s*", "", body))
    # String macros (#define CLASS "UnityEngine.X::") and pieces side by side.
    out = t + "\n" + "\n".join(made)
    for d in re.finditer(r'^#define (\w+) ("[^"]*")\s*$', flat, re.M): out = re.sub(r"\b%s\b(?=\s*\")" % d[1], lambda m: d[2], out)
    return re.sub(r'"([A-Z][^"\n]*)"((?:\s*"[^"\n]*")+)', lambda m: '"' + m[1] + "".join(re.findall(r'"([^"]*)"', m[2])) + '"', out)
def split_text(s):
    parts, cur, quoted, depth = [], "", False, 0
    for ch in s:
        if ch == '"': quoted = not quoted
        if not quoted: depth += (ch in "(<[") - (ch in ")>]")
        if ch == "," and not quoted and depth == 0: parts.append(cur.strip()); cur = ""
        else: cur += ch
    return parts + [cur.strip()]
# Properties Unity 6 renamed.
RENAMED = {"_velocity": "_linearVelocity", "_drag": "_linearDamping", "_angularDrag": "_angularDamping"}
names = set()
for f in list(root.glob("runtime/**/*.cpp")) + list(root.glob("runtime/**/*.h")):
    if f == out: continue
    t = expand(f.read_text(errors="replace"))
    names.update(re.findall(r'"([A-Z][\w.]+(?:[./][\w`]+)*::[\w.]+\([^"]*\))"', t))
    for prop in re.finditer(r'RADICAL_DIRECT_PROP\(\s*"([^"]+)"\s*,\s*(\w+)\s*,\s*[^,]+,\s*"([^"]+)"', t):
        names.update({f"{prop[1]}::get_{prop[2]}()", f"{prop[1]}::set_{prop[2]}({prop[3]})"})
    for m in macro.finditer(t): impl[m[1]] = (m[2].strip(), split(re.sub(r"\s+", " ", m[4])))
SCALAR = {"System.Single": "float", "System.Boolean": "bool", "System.Double": "double", "System.Int64": "int64_t", "System.UInt64": "uint64_t"}
# What each call returns in the game's own Unity (work/icalls/signatures.txt, beside the list of calls).
returns = {}
for l in open(pathlib.Path(sys.argv[1]).parent / "signatures.txt"):
    m = re.match(r"\s+M (?:(?:public|static|virtual) )*(\S.*?) (\S+::.*)$", l.rstrip())
    if m: returns[m[2].replace(", ", ",")] = m[1]
SPAN = "UnityEngine.Bindings.ManagedSpanWrapper&"
made, left = [], []
for n in sorted(set(need) - names):
    m = re.match(r"(.+)::([\w.]+)\((.*)\)$", n)
    cls, meth, args = m[1], m[2], split(m[3])
    base = meth if meth.endswith("_Injected") else meth + "_Injected"
    if cls in ("UnityEngine.Rigidbody", "UnityEngine.Rigidbody2D"):
        base = re.sub(r"^([gs]et)(_\w+?)(?=_Injected$)", lambda m: m[1] + RENAMED.get(m[2], m[2]), base)
    hit = None
    for cand, (ret, cargs) in impl.items():
        c = re.match(r"(.+)::([\w.]+)\((.*)\)$", cand)
        if not c or c[1] != cls or c[2] != base: continue
        want = split(c[3])
        # A string the newer calls write to a last parameter, returned here.
        text = returns[n] == "System.String" and ret == "void" and want and want[-1] == SPAN and len(cargs) == len(want)
        if text: want = want[:-1]
        inst = len(want) == len(args) + 1 and want[0] == "System.IntPtr"
        rest = want[1:] if inst else want
        if not inst and len(want) != len(args): continue
        ok = all(a == w or (a == "System.String" and w == SPAN) or (w == "System.IntPtr" and a != "System.String" and not a.endswith("&") and a not in SCALAR and not a.startswith("System."))
                 for a, w in zip(args, rest))
        if ok and len(cargs) == len(want) + bool(text) and (text or returns[n] != "System.String" or "String" in ret):
            hit = (cand, "text" if text else ret, cargs, inst, rest); break
    if not hit: left.append(n); continue
    made.append((n, *hit))
if "--left" in sys.argv:
    print("\n".join(left)); sys.exit()
if "--list" in sys.argv:
    print(len(set(need)), "needed;", len(set(need) & names), "there;", len(made), "to forward;", len(left), "missing")
    for n, *_ in made: print("  +", n)
    sys.exit()
# Plain managed classes, whose native pointer is their m_Ptr field.
PLAIN = {"UnityEngine." + c for c in ("MaterialPropertyBlock", "AnimationCurve", "AsyncOperation", "RectOffset", "Gradient")}
def native(cls, var): return f"{'plain_ptr' if cls in PLAIN else 'managed::cached_ptr'}({var})"
L = ['// Generated by hand-vita\'s tools/make_direct_icalls.py; do not edit.', '// Unity 2021\'s names of engine calls, forwarded to the implementation of the newer names.',
     '#include <cstdint>', '', '#include "scripting/icalls.h"', '#include "scripting/il2cpp_api.h"', '#include "scripting/managed.h"', '',
     'using namespace radical;', '', 'namespace {', '',
     'intptr_t plain_ptr(Il2CppObject* obj) {', '    intptr_t ptr = 0;', '    if (obj) managed::instance_field(obj, "m_Ptr", &ptr);', '    return ptr;', '}', '',
     '// The newer calls return an object as a GC handle (managed::return_object).',
     '[[maybe_unused]] Il2CppObject* from_handle(intptr_t handle) {',
     '    return handle ? il2cpp::il2cpp_gchandle_get_target(reinterpret_cast<Il2CppGCHandle>(handle)) : nullptr;', '}', '',
     '// A string as the newer calls take it: its characters and their number.', 'struct Span {', '    managed::ManagedSpanWrapper span{};',
     '    explicit Span(Il2CppString* s) {', '        if (s) span = {il2cpp::il2cpp_string_chars(s), il2cpp::il2cpp_string_length(s)};', '    }', '};', 'void* span_of(Span&& s) { return &s.span; }', '',
     '// The string a newer call wrote (managed::set_out_string), whose copy this frees.', 'Il2CppString* text_of(managed::ManagedSpanWrapper& out) {',
     '    if (!out.begin) return nullptr;', '    if (!out.length) return il2cpp::il2cpp_string_new("");',
     '    Il2CppString* s = il2cpp::il2cpp_string_new_utf16(static_cast<const Il2CppChar*>(out.begin), out.length);',
     '    managed::bindings_free(out.begin);', '    return s;', '}', '', '}  // namespace', '']
for i, (n, cand, ret, cargs, inst, rest) in enumerate(made):
    ctypes = []
    for a in cargs:
        t = re.sub(r"\s*\b\w+$", "", a).strip() if not a.endswith("*") and re.search(r"[\s*&]", a) else a
        ctypes.append("void*" if "*" in t or "&" in t else t)
    old = split(re.match(r".+::[\w.]+\((.*)\)$", n)[1])
    params, call = [], []
    if inst: params.append("Il2CppObject* self"); call.append(native(re.match(r"(.+)::", n)[1], "self")); ctypes_rest = ctypes[1:]
    else: ctypes_rest = ctypes
    for j, (a, w, t) in enumerate(zip(old, rest, ctypes_rest)):
        if w == SPAN and a != w: params.append(f"Il2CppString* a{j}"); call.append(f"span_of(Span(a{j}))")
        elif a != w: params.append(f"Il2CppObject* a{j}"); call.append(native(a, f"a{j}"))
        else: params.append(f"{t} a{j}"); call.append(f"a{j}")
    obj = ret == "intptr_t" and returns[n] != "System.IntPtr"
    assert returns[n] != "UnityEngine.AsyncOperation", n + ": an operation's id is no GC handle"
    r = "Il2CppObject*" if obj else ("void*" if "*" in ret else ret)
    fwd = f"target({', '.join(call)})"
    if ret == "text":
        L += [f'RADICAL_ICALL("{n}", Il2CppString*, direct_generated_{i}, ({", ".join(params)})) {{',
              f'    static const auto target = reinterpret_cast<void (*)({", ".join(ctypes)})>(icalls::registered_for_test(',
              f'        "{cand}"));', '    managed::ManagedSpanWrapper out{};', f'    target({", ".join(call + ["&out"])});',
              '    return text_of(out);', '}', '']
        continue
    L += [f'RADICAL_ICALL("{n}", {r}, direct_generated_{i}, ({", ".join(params)})) {{',
          f'    static const auto target = reinterpret_cast<{"void*" if "*" in ret else ret} (*)({", ".join(ctypes)})>(icalls::registered_for_test(',
          f'        "{cand}"));',
          f'    {"" if ret == "void" else "return "}{"from_handle(" + fwd + ")" if obj else fwd};', '}', '']
out.write_text("\n".join(L))
print(len(made), "forwarders;", len(left), "still missing")

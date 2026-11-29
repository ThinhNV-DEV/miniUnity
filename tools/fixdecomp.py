#!/usr/bin/env python3
import re,sys,os
natives=[]
def split_params(rest):
    ps=rest[rest.index('(')+1:rest.rindex(')')].strip()
    if not ps: return []
    return [x.strip() for x in ps.split(',')]
def argnames(rest):
    r=[]
    for p in split_params(rest):
        toks=p.split()
        mod=toks[0] if toks[0] in ('ref','out','in') else ''
        r.append((mod+' ' if mod else '')+toks[-1])
    return r
def replace_method(s, signature, body):
    # replace the brace block that follows `signature` with `body` (Unity 6 string marshalling -> MiniUnity natives)
    i=s.find(signature)
    if i<0: return s
    j=s.index('{', i); depth=0
    for k in range(j, len(s)):
        if s[k]=='{': depth+=1
        elif s[k]=='}':
            depth-=1
            if depth==0: return s[:j]+'{ '+body+' }'+s[k+1:]
    return s
# Unity 6 bindings marshal strings through internal ManagedSpanWrapper / *_Injected methods: route them to the 2022.3-style natives.
UNITY6_STRING_METHODS={
    'LayerMask.cs':[('public static string LayerToName(int layer)','return MiniUnity.Native.LayerMask_LayerToName(layer);'),
                    ('public unsafe static int NameToLayer(string layerName)','return MiniUnity.Native.LayerMask_NameToLayer(layerName);')],
}
src,dst=sys.argv[1],sys.argv[2]
for f in sorted(os.listdir(src)):
    if not f.endswith('.cs'): continue
    s=open(os.path.join(src,f)).read()
    out=[]
    lines=s.split('\n')
    i=0
    for ln in lines:
        st=ln.strip()
        if st.startswith('using ') and any(x in st for x in ['Unity.IL2CPP','UnityEngine.Bindings','UnityEngine.Scripting','UnityEngineInternal','UnityEngine.Internal']): continue
        if st.startswith('[') and st.endswith(']') and not re.match(r'\[(StructLayout|FieldOffset|Serializable|Obsolete|Flags|DefaultMember|AttributeUsage|SerializeField|NonSerialized|EditorBrowsable)\b', st):
            continue
        ln=re.sub(r'\[DefaultValue\([^\]]*\)\]\s*','',ln)
        m=re.match(r'^(\s*)(.*?)\bextern\s+(.*\));\s*$',ln)
        if m:
            ind,pre,rest=m.groups()
            name=re.search(r'(\w+)\s*\(',rest).group(1)
            args=argnames(rest); params=rest[rest.index("(")+1:rest.rindex(")")]
            if not re.search(r'\bstatic\b', pre):
                # Unity 6 binds some struct methods as instance externs (readonly): pass the receiver explicitly
                args=['this']+args; params=f'in {f[:-3]} _unity_self'+(', '+params if params.strip() else '')
            out.append(f'{ind}{pre}{rest} => MiniUnity.Native.{f[:-3]}_{name}({", ".join(args)});')
            ret=rest[:rest.index(name)].strip()
            natives.append(f'        public static {ret} {f[:-3]}_{name}({params}) => throw new System.NotImplementedException("{f[:-3]}.{name}");')
            continue
        # strip [DefaultValue(..)] inline param attributes
        ln=re.sub(r'\[DefaultValue\([^\]]*\)\]\s*','',ln)
        # readonly members (Unity 6) cannot pass `ref this`
        ln=ln.replace('(ref this,','(ref System.Runtime.CompilerServices.Unsafe.AsRef(in this),')
        out.append(ln)
    s='\n'.join(out)
    if 'ManagedSpanWrapper' in s:
        for sig,body in UNITY6_STRING_METHODS.get(f,[]):
            s=replace_method(s,sig,body)
        s='\n'.join(l for l in s.split('\n') if not ('ManagedSpanWrapper' in l and '_Injected(' in l and '=> MiniUnity.Native.' in l))
    s=re.sub(r'^namespace ([\w.]+);', r'namespace \1 {', s, count=1, flags=re.M)+'\n}\n'
    open(os.path.join(dst,f),'w').write(s)


if len(sys.argv)>3:
    open(sys.argv[3],'w').write('using UnityEngine;\nnamespace MiniUnity {\n    public static partial class Native {\n'+'\n'.join(natives)+'\n    }\n}\n')

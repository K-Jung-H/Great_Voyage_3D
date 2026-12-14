import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

process.chdir(fileURLToPath(new URL('../../', import.meta.url)));
const atlas = 'Documentation/CodeAtlas.html';
const read = p => fs.readFileSync(p, 'utf8');
const hash = p => createHash('sha256').update(fs.readFileSync(p)).digest('hex');
const template = read(atlas);
const marker = 'id="dataset">';
const start = template.indexOf(marker) + marker.length;
const end = template.indexOf('</script>', start);
const old = JSON.parse(template.slice(start, end));
const check = process.argv.includes('--check');
const full = process.argv.includes('--full');
const all = fs.readdirSync('Assets', {recursive:true})
    .map(p => 'Assets/' + p.replaceAll('\\','/')).sort();
const config = ['Packages/manifest.json','Packages/packages-lock.json',
    ...['ProjectVersion.txt','EditorBuildSettings.asset','ProjectSettings.asset',
        'GraphicsSettings.asset','QualitySettings.asset'].map(p=>'ProjectSettings/'+p)];
const inputs = all.filter(p=>fs.statSync(p).isFile()).concat(config);
const inventory = inputs.map(path => ({path, sha256:hash(path)}));
const before = new Map(old.inventory.map(x=>[x.path,x.sha256]));
const changes = new Set(inventory.filter(x=>x.sha256!==before.get(x.path)).map(x=>x.path));
const current = new Set(inputs);
for (const p of before.keys()) if (!current.has(p)) changes.add(p);
const structure = [...changes].some(p=>config.includes(p)||/\.(asmdef|asmref)$/.test(p));
const scripts = inputs.filter(p=>p.endsWith('.cs'));
const selected = new Set(scripts.filter(p=>full || structure || changes.has(p)));
// Added and moved source may introduce overloads or extension methods with no prior edges.
if ([...selected].some(p=>!before.has(p))) for(const p of scripts) selected.add(p);
const previous = new Map(old.files.map(f=>[f.path,f]));

// Include reverse references and every declaration of a partial type.
const dirtyIds = new Set(old.files.filter(f=>changes.has(f.path)).flatMap(f=>f.symbols.map(s=>s.id)));
for (const f of old.files) {
    if (!scripts.includes(f.path)) continue;
    if (f.symbols.some(s=>dirtyIds.has(s.id)) || f.edges.some(e=>dirtyIds.has(e.to)))
        selected.add(f.path);
}
console.log('Changed inputs', changes.size, 'C# analysis', selected.size, '/', scripts.length);
if (!changes.size && !full) process.exit(0);
if (check && !full) {
    console.error([...changes].join('\n'));
    process.exit(1);
}

function analyze() {
    if (!selected.size) return [];
    const dir = fs.mkdtempSync(path.join(os.tmpdir(),'GVAtlas-'));
    const list = path.join(dir,'selected.txt'), result = path.join(dir,'result.json');
    const run = args => execFileSync('dotnet',args,{stdio:'inherit'});
    try {
        fs.writeFileSync(list,[...selected].join('\n'));
        run(['build','Tools/CodeAtlas/Analyzer.csproj','--artifacts-path',dir,'-v:q']);
        run([path.join(dir,'bin/Analyzer/debug/Analyzer.dll'),result,list]);
        const files = JSON.parse(read(result));
        if (files.length!==selected.size) throw Error('Incomplete C# analysis');
        return files;
    } finally {
        fs.rmSync(dir,{recursive:true,force:true});
    }
}

function contract(file) {
    return JSON.stringify(file?.symbols.filter(s=>s.access!=='Private')
        .map(s=>[s.id,s.access,s.signature,s.output,s.attrs]));
}

let updated = analyze();
// Overload resolution may change even in files with no previous edge to the declaration.
if (selected.size < scripts.length &&
    updated.some(f=>contract(f)!==contract(previous.get(f.path)))) {
    console.log('Contract changed, expanding analysis to all scripts');
    selected.clear();
    const done = new Set(updated.map(f=>f.path));
    for (const p of scripts) if (!done.has(p)) selected.add(p);
    updated.push(...analyze());
}
const byPath = new Map(updated.map(f=>[f.path,f]));
const files = scripts.map(p=>byPath.get(p) || previous.get(p));
const asm = [], assets = [], graphics = [], guids = {};
const short = p=>path.basename(p).split('.')[0];
const refreshLinks = full || [...changes].some(p=>p.endsWith('.meta'));
const reuse = (collection,p) => !full && !changes.has(p) && collection.find(x=>x.path===p);
const yaml = p=>/\.(unity|prefab|asset|mat|inputactions)$/.test(p)
    && (p.startsWith('Assets/') || p.endsWith('.unity'));
if (refreshLinks || [...changes].some(yaml)) {
    for (const p of all.filter(p=>p.endsWith('.meta'))) {
        const guid = read(p).match(/^guid: (\w+)/m)?.[1];
        if (guid) guids[guid]=p.slice(0,-5);
    }
}
for (const p of all.filter(p=>p.endsWith('.asmdef'))) {
    const t=JSON.parse(read(p));
    asm.push({path:p,name:t.name,refs:t.references||[],platform:t.includePlatforms||[],
        exclude:t.excludePlatforms||[],unsafe:!!t.allowUnsafeCode,noEngine:!!t.noEngineReferences});
}
for (const p of all.filter(yaml)) {
    const cached = !refreshLinks && reuse(old.assets,p);
    if (cached) { assets.push(cached); continue; }
    const links=[], components=[], ids=new Set(), t=read(p);
    let obj='', current='', component;
    for (const [i,l] of t.split(/\r?\n/).entries()) {
        const m=l.match(/^--- !u!(\d+) &(-?\d+)/);
        if (m) {
            obj=m[2]; ids.add(obj); current=''; component=null;
            continue;
        }
        const g=l.match(/guid: ([0-9a-f]{32})/), key=l.trim().split(':')[0];
        if (g) {
            const target=guids[g[1]] || g[1];
            links.push({line:i+1,object:obj,key,target});
            if (key==='m_Script' && target.startsWith('Assets/')) {
                component={object:obj,script:target,fields:[]};
                components.push(component);
            }
        } else if (component) {
            if (/^  \w+:/.test(l)) current=key;
            for(const x of l.matchAll(/\{fileID: (-?\d+)\}/g))
                component.fields.push({field:current,id:x[1],line:i+1});
        }
    }
    const local=components.flatMap(c=>c.fields).filter(x=>x.id!=='0'&&!ids.has(x.id));
    const actions=p.endsWith('.inputactions')?JSON.parse(t).maps.map(m=>[m.name,m.actions.map(x=>x.name)]):undefined;
    assets.push({path:p,links,components,local,actions});
}
for (const p of all.filter(p=>p.startsWith('Assets/') && /\.(compute|shader|hlsl)$/.test(p))) {
    const cached = reuse(old.graphics,p);
    if (cached) { graphics.push(cached); continue; }
    const functions=[], includes=[], kernels=[];
    for(const [i,l] of read(p).split(/\r?\n/).entries()) {
        const fn=l.match(/^\s*(?:inline\s+)?(\w+)\s+(\w+)\s*\(([^;]*)/);
        if(fn&&!['return','else'].includes(fn[1])&&!l.includes(';')&&!l.includes('='))
            functions.push({name:fn[2],signature:l.trim(),line:i+1});
        const inc=l.match(/#include\s+"([^"]+)/), kernel=l.match(/#pragma kernel (\w+)/);
        if(inc) includes.push(inc[1]);
        if(kernel) kernels.push(kernel[1]);
    }
    graphics.push({path:p,functions,kernels,includes});
}

for (const name of ['Assembly-CSharp','Assembly-CSharp-Editor']) {
    const editor=name.endsWith('Editor');
    asm.push({path:name+'.csproj', name, platform:editor?['Editor']:[],
        refs:editor?['Assembly-CSharp']:[], exclude:[],
        unsafe:read(name+'.csproj').includes('<AllowUnsafeBlocks>true'), noEngine:false});
}
const ids=new Set(files.flatMap(f=>f.symbols.map(s=>s.id)));
for(const f of updated) {
    const prior=previous.get(f.path) || old.files.find(x=>
        !scripts.includes(x.path) && x.symbols.some(a=>!a.owner && f.symbols.some(b=>a.id===b.id)));
    const reviews=new Map(prior?.symbols.filter(s=>s.basis==='review').map(s=>[s.id,s.role]));
    const parts=f.path.split('/');
    f.area=parts[1]==='Ocean'?'Ocean/DWT':parts.at(-2);
    f.assembly=asm.filter(a=>f.path.startsWith(path.posix.dirname(a.path)+'/'))
        .sort((a,b)=>b.path.length-a.path.length)[0]?.name ||
        (parts.includes('Editor')?'Assembly-CSharp-Editor':'Assembly-CSharp');
    f.role=prior?.role || short(f.path);
    f.kernelRefs=Array.from(read(f.path).matchAll(/FindKernel\("(\w+)"\)/g),x=>x[1]);
    for (const e of f.edges) if(!ids.has(e.to)&&e.kind!=='external') e.kind='implicit';
    for (const s of f.symbols.filter(s=>s.kind==='Method')) {
        const note=reviews.get(s.id);
        const test=s.attrs.some(x=>/^(Test|UnityTest|TestCase)Attribute$/.test(x));
        const actions=f.edges.filter(e=>e.from===s.id&&['call','external'].includes(e.kind))
            .map(e=>e.to.split('(')[0].split('.').at(-1)).filter(x=>!x.startsWith('#'));
        const calls=[...new Set(actions)].slice(0,5).join(', ');
        s.basis=note?'review':test?'test':'derived';
        s.role=note || (test?'검증 · '+s.name.replace(/([a-z])([A-Z])/g,'$1 $2'):
            f.role+' / '+(s.name==='.ctor'?'초기화':s.name)+(calls?' · '+calls:''));
    }
}
for (const f of files) for (const e of f.edges) {
    if (['call','new'].includes(e.kind) && (!ids.has(e.from)||!ids.has(e.to)))
        throw Error('Unresolved call, retry --full: '+e.to);
}
if (assets.some(a=>a.local.length)) throw Error('Dangling local fileID in serialized components');
if (inventory.some(x=>hash(x.path)!==x.sha256)) throw Error('Inputs changed while indexing');
const next = { ...old,files,asm,graphics,assets,inventory };
if (!check) {
    next.date = new Date().toLocaleDateString('sv-SE',{timeZone:'Asia/Seoul'});
    next.scope = 'working tree';
    try {
        next.head = execFileSync('git',['rev-parse','HEAD'],{encoding:'utf8',stdio:['ignore','pipe','pipe']}).trim();
    } catch {
        next.head = null;
    }
}
if (check) {
    for (const key of ['files','asm','graphics','assets','inventory']) {
        const prior = new Map(old[key].map(x=>[x.path,x]));
        const diff = next[key].filter(x=>JSON.stringify(x)!==JSON.stringify(prior.get(x.path)));
        if (diff.length || next[key].length!==old[key].length)
            throw Error('Index mismatch in '+key+': '+diff.map(x=>x.path).join(', '));
    }
    console.log('Full analysis matches index');
} else {
    if (read(atlas)!==template) throw Error('Index changed during analysis');
    const body=JSON.stringify(next).replaceAll('<','\\u003c');
    const tmp=atlas+'.'+process.pid+'.tmp';
    const header = next.date+'　/　'+(next.head?.slice(0,7)||'local')+' + 작업 트리　/　정적 분석';
    const prefix = template.slice(0,start).replace(/<small>[^<]*정적 분석/,'<small>'+header);
    fs.writeFileSync(tmp,prefix+body+template.slice(end),{flag:'wx'});
    fs.renameSync(tmp,atlas);
}

/**
 * Makes the soldiers in assets/troops with AvatarLab, from its last commit. Its folder is only read.
 *   node tools/avatars.cjs <AvatarLab folder> <work folder> [--sheet]
 * --sheet only draws a picture of everybody, in every style, into the work folder.
 */
const path = require('path'), fs = require('fs'), { spawnSync } = require('child_process');
const STYLE = 'chunky'; // Tom's choice: light enough for a whole army
const CLIPS = ['rifle_idle', 'rifle_aim', 'rifle_fire', 'run_rifle', 'walk_aim', 'fence_vault_run', 'rifle_crouch_aim', 'death_back', 'death_front'];
const suit = 'spacesuit:Suit=hexsuit#23272c,Seams=glow#4fd0ff', gloves = 'tacgloves:Fabric=rubber#26282c,Knuckles=panel#8f8a80', boots = 'sciboots:Shell=panel#b9ad96';
const armour = (plate, accent, bulk = 1) => [`sciarmor:Plating=panel${plate},Core=glow#46d9ff,bulk=${bulk}`, `sciplates:Plating=panel${plate},Accent=ceramic${accent}`], helm = shell => `scihelm:Shell=panel${shell},Visor=glass#2fb6c8,Lights=glow#59e4ff`;
// one entry per look: what is changed on AvatarLab's own archetype before it is generated
const WHO = {
  rifle: { base: 'trooper', seed: 3, set: { hm: 184, wear: [suit, 'sciboots', ...armour('#cbbfa6', '#b8502a'), helm('#cbbfa6'), gloves, 'utilitybelt'], equip: ['laser'] } },
  rifle_b: { base: 'trooper', seed: 12, set: { hm: 180, hf: 174, female: 1, wear: [suit, 'sciboots', ...armour('#bfae8e', '#b8502a'), gloves, 'goggles:Lens=glass#2fb6c8', 'utilitybelt', 'backpack:Fabric=nylon#8a4a2a'], equip: ['laser'], hairF: 'undercut|bob' } },
  gunner: { base: 'trooper', seed: 5, set: { hm: 202, muscle: [1, 1], weight: [0.6, 0.7], wear: [suit, 'sciboots', ...armour('#77766c', '#c85a22', 1.6), helm('#77766c'), gloves, 'exoframe:Frame=ceramic#b8502a', 'utilitybelt'], equip: ['lightmg'] } },
  marksman: { base: 'trooper', seed: 8, set: { hm: 181, muscle: [0.4, 0.5], wear: ['zonesuit:Fabric=canvas#6f6a55,Reinforcement=rubber#2c2e2c', 'combatboots', 'chestrig', 'gasmask:Lens=glass#35c6d8', 'hood:Cloth=canvas#8d7f62,cape=0.8', gloves, 'kneepads'], equip: ['sniper'] } },
  grenadier: { base: 'trooper', seed: 21, set: { hm: 186, muscle: [0.85, 0.95], wear: [suit, 'sciboots', ...armour('#b5532a', '#d8cbb0', 1.25), helm('#b5532a'), gloves, 'bandolier', 'utilitybelt'], equip: ['drumsmg'] } },
  medic: { base: 'trooper', seed: 30, set: { hm: 179, hf: 172, wear: [suit, 'sciboots', ...armour('#e6e8e6', '#2f9fae'), helm('#e6e8e6'), gloves, 'airtank:Tanks=ceramic#2f9fae', 'utilitybelt'], equip: ['smg'] } },
};
if (!process.versions.electron) {
  const [, , avatar, work, sheet] = process.argv, at = path.resolve(work); fs.mkdirSync(at, { recursive: true });
  const tar = spawnSync('git', ['-C', avatar, 'archive', 'HEAD', 'src', 'public/data', 'lab.html'], { maxBuffer: 1 << 30 }); if (tar.status) throw new Error(String(tar.stderr));
  spawnSync('tar', ['-xf', '-', '-C', '.'], { cwd: at, input: tar.stdout, stdio: ['pipe', 'inherit', 'inherit'] });
  const mods = path.join(at, 'node_modules'); if (!fs.existsSync(mods)) fs.symlinkSync(path.resolve(avatar, 'node_modules'), mods, 'junction');
  fs.writeFileSync(path.join(at, 'vite.config.mjs'), "export default { base: './', build: { target: 'es2022', rollupOptions: { input: 'lab.html' } } };\n");
  if (!fs.existsSync(path.join(at, 'dist/lab.html'))) { const v = spawnSync(process.execPath, [path.resolve(avatar, 'node_modules/vite/bin/vite.js'), 'build', '--logLevel', 'warn'], { cwd: at, stdio: 'inherit' }); if (v.status) process.exit(v.status); }
  process.exit(spawnSync(require(path.resolve(avatar, 'node_modules/electron')), [__filename, path.join(at, 'dist'), sheet ? 'sheet' : 'make', at], { stdio: 'inherit' }).status ?? 1);
}
const { app, BrowserWindow, protocol, net } = require('electron'), { pathToFileURL } = require('url'), [root, job, work] = process.argv.slice(-3), out = path.join(__dirname, '../assets/troops');
app.setPath('userData', path.join(app.getPath('temp'), 'lantern-war-avatars')); protocol.registerSchemesAsPrivileged([{ scheme: 'app', privileges: { standard: true, secure: true, supportFetchAPI: true } }]);
app.whenReady().then(async () => {
  protocol.handle('app', r => net.fetch(pathToFileURL(path.join(root, decodeURIComponent(new URL(r.url).pathname))).toString()));
  const w = new BrowserWindow({ show: false, width: 1500, height: 1500, webPreferences: { backgroundThrottling: false } }); w.webContents.on('console-message', e => { if (e.level === 'error') console.log('PAGE', e.message); });
  await w.loadURL('app://lab/lab.html?tex=256'); const js = s => w.webContents.executeJavaScript(s); for (let i = 0; i < 300 && !(await js('!!window.lab?.exp')); i++) await new Promise(r => setTimeout(r, 100));
  await js(`window.who = (k, style) => { const W = ${JSON.stringify(WHO)}[k], A = lab.ARCHETYPES.find(a => a.id === W.base), was = { ...A }; Object.assign(A, W.set); try { return lab.generate(W.base, W.seed, { style }); } finally { for (const x of Object.keys(A)) if (!(x in was)) delete A[x]; Object.assign(A, was); } }; 0`);
  if (job === 'sheet') {
    const png = await js(`(async () => { const rows = []; for (const s of ['chunky', 'stylized', 'realistic']) for (const k of ${JSON.stringify(Object.keys(WHO))}) rows.push([who(k, s), 'rifle_aim', [0.1]]); const log = await lab.anim(rows, 260, 420, 6); return [log, document.querySelector('body > canvas').toDataURL('image/png')]; })()`);
    console.log(png[0] || 'sheet ok'); fs.writeFileSync(path.join(work, 'troops_sheet.png'), Buffer.from(png[1].split(',')[1], 'base64')); app.exit(0); return;
  }
  const have = await js('lab.CLIPS.map(c => c.id)'); console.log('not in AvatarLab:', CLIPS.filter(c => !have.includes(c)).join(' ') || 'nothing'); fs.mkdirSync(out, { recursive: true });
  for (const k of Object.keys(WHO)) {
    const x = await js(`lab.exp(who('${k}', '${STYLE}'), { ...lab.ENGINES.godot.set, name: '${k}', clips: ${JSON.stringify(CLIPS)}, mergeMeshes: true, textureSize: 1024, grips: false, sockets: true, fpArms: true, animations: 'embedded', lods: [0.22] })`);
    for (const [f, b] of x.files) { fs.writeFileSync(path.join(out, path.basename(f)), Buffer.from(b, 'base64')); console.log(k, path.basename(f), (Buffer.byteLength(b, 'base64') / 1e6).toFixed(1) + ' MB'); }
  }
  app.exit(0);
}).catch(e => { console.error(e); app.exit(1); });

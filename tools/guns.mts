/**
 * Makes the troopers' detailed guns in assets/guns with NoorArmory. Its folder is only read. Run this inside the NoorArmory folder:
 *   npx --no-install tsx <this file> <NoorArmory folder> <game folder>/assets/guns
 * Every gun comes in three versions: full, about 2,000 and about 700 triangles.
 */
import { mkdirSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
const [armory, out] = process.argv.slice(2).map(p => resolve(p)), from = (p: string) => import(pathToFileURL(join(armory, p)).href);
const { makeRecipe } = await from('src/core/recipe.ts'), { DEFAULT_EXPORT, exportFiles } = await from('src/export/exporter.ts');
// look (see Soldier.Looks) -> weapon and style; nobody runs around with an open bipod
const GUNS: Record<string, [string, string]> = {
  rifle: ['rifle_advanced', 'corporate'], rifle_b: ['rifle_sleek', 'prototype'], gunner: ['gun_squad', 'support'], marksman: ['rifle_magnetic', 'sniper'],
  grenadier: ['rifle_pulse', 'marine'], medic: ['smg_tactical', 'security'], flamer: ['cannon_fusion', 'fusion'],
};
mkdirSync(out, { recursive: true });
for (const [look, [type, style]] of Object.entries(GUNS)) {
  const recipe = makeRecipe(type, style); for (const [place, a] of Object.entries<{ type: string }>(recipe.attachments)) if (a.type.includes('bipod')) delete recipe.attachments[place];
  if (look !== 'marksman') recipe.attachments.optic = { ...recipe.attachments.optic, ...makeRecipe('rifle_advanced', 'corporate').attachments.optic }; // an open sight to aim through; the other kind shows a number that never changes
  for (const f of await exportFiles(recipe, { ...DEFAULT_EXPORT, name: look, texture: 1024, lods: true, created: '2026-12-29T00:00:00Z' })) {
    if (f.path.endsWith('.noor.json')) continue;
    writeFileSync(join(out, f.path.replace('.lod', '_lod')), f.bytes); console.log(look, f.path, (f.bytes.length / 1e6).toFixed(2) + ' MB');
  }
}

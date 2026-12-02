"""Compare local CN/Steam definitions and icon banks. Offline, stdlib only; no extracted assets."""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import zipfile
from contextlib import ExitStack
from pathlib import Path

from _luac_parser import extract_regions, parse_luac

TABLES = ('OutfitDefs', 'PlaceableDefs')
BANKS = ('UIPackedAtlas', 'UIPackedAtlasNetease')
FIELDS = ('mesh', 'icon', 'diffuseTex', 'diffuse1Tex', 'maskTex', 'shader', 'usePlaceableMesh')


def fold(rows):
    result = {}
    for row in rows:
        if name := row.get('name'):
            result[name] = {**result.get(name, {}), **row}
    return result


def cell(s):
    return '`' + str(s).replace('|', '\\|') + '`' if s else '—'


def fnv(s):
    h = 2166136261
    for b in s.encode():
        h = ((h ^ b) * 16777619) & 0xFFFFFFFF
    return h


def report(cn, steam):
    resources = steam / 'data/assets/initial/Data/Resources'
    pak = cn / 'pak'
    lines = ['# 🔎 网易国服附加装扮与材质对照', '',
             '使用本机网易 PC 与 Steam 客户端，只按装扮键比较，不按中文俗称猜测。这里的「仅国服」表示本次两个安装快照的差集，不代表永久或全平台独占。', '',
             '## 🧭 如何读这份清单', '',
             '- 国服用 PAK 承载逻辑资源；通用 OutfitDefs / PlaceableDefs 之上还有 `_Netease.json` 字段补丁。同名不是另一件物品，未写字段继承，显式空值保留。共享 mesh 不代表共享装扮 ID。',
             '- 图标和模型颜色是两条链路。图标要从装扮行定位到 region，再按其 atlas 裁覆盖率（通常为 BC4；云音乐图集则为 BC7 的 RGB 灰度）；网格用 diffuse 引用取色。仅有 mesh 不足以保证两者可用。',
             '- 下表「贴图」和「图标」指静态文件/映射命中，不代表每件均在游戏中逐像素比对。贴图列仅查同名 BC KTX；不否定 ImageDefs 别名、对象材质、放置物或其他后备路径。',
             '- 已核实的美西螈斗篷 `Wing_CapeMC` 和背饰 `Prop_MCAxolotl` 都引用 `CharRampS21Deer` 及 `UIPackedAtlasNetease3`；缺方向元数据时才对这两个材质用实拍验证过的 UV。不要全局翻转图集。', '',
             '复现（Python 标准库，无网络，不写游戏目录）：', '', '```powershell',
             'uv run python scripts/probe/netease_extra.py --cn-root "<国服安装目录>" --steam-root "<Steam 安装目录>" --output docs/dev/20261202/20261202.netease-extra.md', '```', '']
    stamps = []
    with ExitStack() as stack:
        files = {}
        for filename in ('initial.pak', 'images.pak', 'meshes.pak'):
            if filename == 'images.pak' and not (pak / filename).exists():
                continue
            z = stack.enter_context(zipfile.ZipFile(pak / filename))
            for n in z.namelist():
                files.setdefault(n, z)

        def read(n):
            return files[n].read(n)

        def track(label, data):
            stamps.append(f'- `{label}`: `{hashlib.sha256(data).hexdigest()[:16]}`')
            return data

        bank = {}
        for label in BANKS:
            n = 'Data/Resources/' + label + '.lua.luac'
            if n in files:
                for name, region in extract_regions(*parse_luac(track(label, read(n)))).items():
                    bank[name.casefold()] = region['atlas']
        meshes = {re.split(r'_(?:StripAnim|CompOcc|ZipPos|ZipUvs|StripNorm|StripUv13|NoOcc|NoCollision)', Path(n).stem, flags=re.I)[0].casefold()
                  for n in files if n.endswith('.mesh')}
        textures = {Path(n).stem.casefold() for n in files if n.startswith('Data/Images/Bin/BC/') and n.endswith('.ktx')}
        for table in TABLES:
            outfit = table == 'OutfitDefs'
            path = f'Data/Resources/{table}'
            common = fold(json.loads(track('CN/'+table, read(path+'.json'))))
            extra = json.loads(track('CN/'+table+'_Netease', read(path+'_Netease.json'))) if path+'_Netease.json' in files else []
            other = fold(json.loads(track('Steam/'+table, (resources/(table+'.json')).read_bytes())))
            all_cn = fold([*common.values(), *extra]); patches = fold(extra)
            only = all_cn.keys()-other.keys(); common_only = common.keys()-other.keys()
            changed = {k for k in (common.keys() & other.keys()) - patches.keys() if any(common[k].get(f) != other[k].get(f) for f in FIELDS)}
            lines += [f'## 📋 {table}：'+('穿戴装扮' if outfit else '放置物（独立于穿戴 ID）'), '',
                      f'国服通用表 {len(common)} 键，Steam 表 {len(other)} 键；国服补充表 {len(extra)} 行 / {len(patches)} 键。合并后仅国服 {len(only)} 键，双方共有 {len(all_cn.keys() & other.keys())} 键，仅 Steam {len(other.keys()-all_cn.keys())} 键。', '']
            if outfit:
                icons = [bank.get((all_cn[k].get('icon') or '').casefold()) for k in only]
                linked = sum(bool(i and i.casefold() in textures) for i in icons)
                lines += [f'本快照仅国服的 {len(only)} 个装扮键中，{linked} 个可静态关联本地图集文件；包含 NPC/道具变体，不等于玩家可装备件数。', '']
                for example, label in [('CharSkyKid_Prop_Piano', '双方共有的通用装扮（钢琴）'),
                                       ('CharSkyKid_Feet_YellowWellies', '双方都有、国服覆写（雨靴）'),
                                       ('CharSkyKid_Wing_CapeMC', '国服增量（美西螈斗篷）')]:
                    if example not in all_cn:
                        continue
                    cn_mesh = cell(all_cn[example].get('mesh'))
                    steam_mesh = cell(other.get(example, {}).get('mesh'))
                    lines += [f'- {label}：{cell(example)}，国服 mesh {cn_mesh} / Steam mesh {steam_mesh}。']
                lines += ['', '搜索线索：`MCAxolotl` / `CapeMC`（美西螈），`MCGoldenApple` / `MCVillager`（同系列），`KFCGrandpa`、`EggParty`、`Qixi`、`CloudMusic`。精确模型名见表格，不必靠中文名猜。', '']
            groups = [('🆕 仅国服（含可能在通用表出现的差集）', only), ('🧩 双方都有、国服补充表有记录', patches.keys() & other.keys()), ('🔬 未进补充表，但两边通用表的渲染字段不同', changed)]
            for title, keys in groups:
                lines += [f'### {title} · {len(keys)}', '']
                if not keys:
                    lines += ['无。', '']; continue
                lines += ['| 键'+(' / uint32 ID' if outfit else '')+' | 来源或差异 | Mesh | 颜色贴图 | '+('图标（图集）' if outfit else '说明')+' |', '|---|---|---|---|---|']
                for k in sorted(keys):
                    row = all_cn[k]; mesh = row.get('mesh'); tex = row.get('diffuseTex' if outfit else 'diffuse1Tex'); icon = row.get('icon'); atlas = bank.get((icon or '').casefold()); status = '补充新增' if k not in common else ('仅通用表' if k in common_only and k not in patches else '补充覆盖' if k in patches else '通用表差异')
                    if k in other:
                        diff = [f for f in FIELDS if row.get(f) != other[k].get(f)]
                        status += '：'+('、'.join(diff) if diff else '所查渲染字段相同')
                    detail = (cell(icon)+' → '+(cell(atlas) if atlas and atlas.casefold() in textures else '未命中本地图集') if icon else '无 icon 字段') if outfit else '非衣柜图标表'
                    lines.append('| '+cell(k)+(f' / {fnv(k)}' if outfit else '')+' | '+status+' | '+cell(mesh)+('（未命中基名）' if mesh and mesh.casefold() not in meshes else '')+' | '+cell(tex)+('（未命中 KTX）' if tex and tex.casefold() not in textures else '')+' | '+detail+' |')
                lines.append('')
    lines += ['## 🧾 快照输入指纹', '', '关键输入 SHA-256 前 16 位；相同客户端资料应可生成相同结果。', '', *stamps, '']
    return '\n'.join(lines)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--cn-root', type=Path, required=True)
    parser.add_argument('--steam-root', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    text = report(args.cn_root, args.steam_root)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(text, encoding='utf-8', newline='\n')

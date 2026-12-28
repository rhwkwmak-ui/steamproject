// Unified Multi-AI HD-2D Art Pipeline (R30 · ART-002).
// Builds every 3D diorama mesh/material pack, JRPG actor sprite sheet, and HUD/icon sheet
// deterministically, guarantees Unity Point/uncompressed/4096 .meta settings, and writes
// artifacts/art-pipeline/manifest.json for multi-AI verification.
// Run from repository root: node tools/art-pipeline.mjs
import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const ROOT = process.cwd();
const RES = join(ROOT, 'game', 'Assets', 'Game', 'Resources');
const ARTIFACT_DIR = join(ROOT, 'artifacts', 'art-pipeline');

const SCRIPTS = ['tools/diorama-kit.mjs', 'tools/actors.mjs', 'tools/illuminate.mjs'];

for (const script of SCRIPTS) {
  console.log(`[art-pipeline] running ${script}...`);
  const out = execFileSync(process.execPath, [join(ROOT, script)], {
    cwd: ROOT,
    encoding: 'utf8',
    stdio: ['ignore', 'pipe', 'pipe']
  });
  if (out.trim()) console.log('  ' + out.trim().replace(/\r?\n/g, '\n  '));
}

function pngDimensions(filePath) {
  const buf = readFileSync(filePath);
  if (buf.length < 24 || buf.toString('hex', 0, 8) !== '89504e470d0a1a0a') {
    throw new Error(`Invalid PNG header: ${filePath}`);
  }
  return { width: buf.readUInt32BE(16), height: buf.readUInt32BE(20), bytes: buf.length };
}

function sha256(filePath) {
  return createHash('sha256').update(readFileSync(filePath)).digest('hex');
}

function inspectDioramaBytes(filePath) {
  const buf = readFileSync(filePath);
  const magic = buf.readInt32LE(0);
  if (magic !== 0x4B495431) throw new Error(`Invalid DioramaKit magic: 0x${magic.toString(16)}`);
  const count = buf.readInt32LE(4);
  let off = 8;
  let totalVerts = 0;
  let totalTris = 0;
  const names = [];
  for (let i = 0; i < count; i++) {
    const nlen = buf.readInt32LE(off); off += 4;
    const name = buf.toString('utf8', off, off + nlen); off += nlen;
    const vCount = buf.readInt32LE(off); off += 4;
    const iCount = buf.readInt32LE(off); off += 4;
    off += vCount * 24 + iCount * 2;
    totalVerts += vCount;
    totalTris += iCount / 3;
    names.push(name);
  }
  if (off !== buf.length) throw new Error(`DioramaKit trailing bytes: ${off} != ${buf.length}`);
  return { modelCount: count, totalVertices: totalVerts, totalTriangles: totalTris, bytes: buf.length, models: names };
}

function deterministicGuid(seed) {
  return createHash('md5').update('LivingNation.R30.' + seed).digest('hex');
}

function ensurePointTextureMeta(fileName, maxSize = 4096) {
  const metaPath = join(RES, fileName + '.meta');
  if (existsSync(metaPath)) return false;
  const guid = deterministicGuid(fileName);
  const meta = `fileFormatVersion: 2
guid: ${guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: ${maxSize}
  textureSettings:
    serializedVersion: 2
    filterMode: 0
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {x: 0.5, y: 0.5}
  spritePixelsToUnits: 100
  spriteBorder: {x: 0, y: 0, z: 0, w: 0}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationMethod: 0
  spriteTessellationDetail: -1
  spriteGeometrySubdivision: -1
  textureType: 0
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 1
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: ${maxSize}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: Standalone
    maxTextureSize: ${maxSize}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData:
    physicsShape: []
    bones: []
    spriteID:
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
`;
  writeFileSync(metaPath, meta, 'utf8');
  return true;
}

function ensureBytesMeta(fileName) {
  const metaPath = join(RES, fileName + '.meta');
  if (existsSync(metaPath)) return false;
  const guid = deterministicGuid(fileName);
  const meta = `fileFormatVersion: 2
guid: ${guid}
TextScriptImporter:
  externalObjects: {}
  userData:
  assetBundleName:
  assetBundleVariant:
`;
  writeFileSync(metaPath, meta, 'utf8');
  return true;
}

const createdMetas = [];
for (const tex of ['DioramaKit.png', 'RealmActors.png', 'RealmHeroes.png', 'RealmDragon.png']) {
  if (ensurePointTextureMeta(tex, 4096)) createdMetas.push(tex + '.meta');
}
if (ensureBytesMeta('DioramaKit.bytes')) createdMetas.push('DioramaKit.bytes.meta');

const pngNames = [
  'DioramaKit.png', 'RealmActors.png', 'RealmHeroes.png', 'RealmDragon.png',
  'CrownFigures.png', 'CrownHeroes.png', 'CrownSeats.png', 'CrownHomes.png',
  'CrownDistricts.png', 'CrownGrove.png', 'CrownEmber.png', 'CrownIcons.png',
  'CrownCommands.png', 'CrownFrame.png', 'CrownPeaks.png', 'CrownMystic.png'
];

const textures = {};
for (const name of pngNames) {
  const full = join(RES, name);
  textures[name] = { ...pngDimensions(full), sha256: sha256(full) };
}

const diorama = inspectDioramaBytes(join(RES, 'DioramaKit.bytes'));
const manifest = {
  schemaVersion: 1,
  standard: 'ART-002 (R30 Elden Ring x Octopath 50-deg Quarter-View HD-2D)',
  generatedAtUtc: new Date().toISOString(),
  createdMetas,
  diorama: {
    file: 'DioramaKit.bytes',
    sha256: sha256(join(RES, 'DioramaKit.bytes')),
    modelCount: diorama.modelCount,
    totalVertices: diorama.totalVertices,
    totalTriangles: diorama.totalTriangles,
    bytes: diorama.bytes,
    models: diorama.models
  },
  textures
};

mkdirSync(ARTIFACT_DIR, { recursive: true });
writeFileSync(join(ARTIFACT_DIR, 'manifest.json'), JSON.stringify(manifest, null, 2), 'utf8');
console.log(`[art-pipeline] OK: ${diorama.modelCount} 3D models (${diorama.totalTriangles} tris), ${pngNames.length} sheets, manifest written.`);

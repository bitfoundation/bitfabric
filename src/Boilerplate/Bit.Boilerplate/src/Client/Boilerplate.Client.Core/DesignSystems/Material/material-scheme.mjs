// Prints a color's scheme for _material-colors.scss. In src/Client/Boilerplate.Client.Core, with the color at the end:
// npm install --no-save @material/material-color-utilities@0.4.0
// node_modules/.bin/esbuild DesignSystems/Material/material-scheme.mjs --bundle --platform=node --format=esm | node --input-type=module - 1276c6
import { argbFromHex, hexFromArgb, Blend, Hct, MaterialDynamicColors, SchemeTonalSpot, TonalPalette } from '@material/material-color-utilities';

const roles = [
    'primary', 'on-primary', 'primary-container', 'on-primary-container', 'inverse-primary',
    'secondary', 'on-secondary', 'secondary-container', 'on-secondary-container',
    'tertiary', 'on-tertiary', 'tertiary-container', 'on-tertiary-container',
    'error', 'on-error', 'error-container', 'on-error-container',
    'surface', 'surface-dim', 'surface-bright', 'surface-container-lowest', 'surface-container-low', 'surface-container',
    'surface-container-high', 'surface-container-highest', 'on-surface', 'surface-variant', 'on-surface-variant',
    'outline', 'outline-variant', 'inverse-surface', 'inverse-on-surface', 'scrim', 'shadow'
];
const customs = { success: '#228422', warning: '#EDAE12', info: '#6B737C', severe: '#CE4207' };

const color = (process.argv[2] ?? '').replace('#', '').toLowerCase();
if (!/^[0-9a-f]{6}$/.test(color)) throw new Error('Name the color as RRGGBB.');

const seed = argbFromHex(color);
const schemes = [false, true].map(isDark => new SchemeTonalSpot(Hct.fromInt(seed), isDark, 0));
const line = (name, light, dark) => `        ${name}: (${hexFromArgb(light).toUpperCase()}, ${hexFromArgb(dark).toUpperCase()})`;

const lines = roles.map(role => {
    const dynamic = MaterialDynamicColors[role.replace(/-(.)/g, (_, letter) => letter.toUpperCase())];
    return line(role, ...schemes.map(scheme => dynamic.getArgb(scheme)));
});

for (const [name, custom] of Object.entries(customs)) {
    const palette = TonalPalette.fromInt(Blend.harmonize(argbFromHex(custom), seed));
    lines.push(line(`custom-${name}`, palette.tone(40), palette.tone(80)),
        line(`custom-on-${name}`, palette.tone(100), palette.tone(20)),
        line(`custom-${name}-container`, palette.tone(90), palette.tone(30)),
        line(`custom-on-${name}-container`, palette.tone(30), palette.tone(90)));
}

console.log(`    "${color}": (\n${lines.join(',\n')}\n    )`);

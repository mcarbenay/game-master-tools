import type { Plugin } from 'postcss';

const MIX = /color-mix\(in srgb, (var\([^)]+\)|[^,()]+) [\d.]+%, transparent\)/g;

const IS = /:is\(([^()>+~]+)\)/;

/** One selector for each word of ":is()". Its older name would do, but it weighs more than what it holds, and would win over other rules. */
const spread = (selector: string): string[] => {
  const found = IS.exec(selector);
  return found ? found[1].split(',').flatMap((one) => spread(selector.replace(IS, () => one.trim()))) : [selector];
};

/**
 * The web engine of a television keeps the age of the television: Chromium 76 on a Samsung of 2021.
 * Where the style uses newer words, says it first, or apart, in words it knows.
 */
export const olderTelevisions: Plugin = {
  postcssPlugin: 'older-televisions',
  Rule(rule) {
    if (IS.test(rule.selector)) rule.selectors = rule.selectors.flatMap(spread);
  },
  Declaration(declaration, { AtRule }) {
    const { value, parent } = declaration;
    if (/\ddvh/.test(value)) {
      const older = value.replace(/(\d)dvh/g, '$1vh');
      const before = declaration.prev();
      if (before?.type !== 'decl' || before.value !== older) declaration.cloneBefore({ value: older });
    }
    // Such a value is only found wrong once its variable is read: too late to fall back on the line before.
    if (value.includes('color-mix(') && parent?.type === 'rule') {
      const older = value.replace(MIX, '$1');
      if (older === value) return;
      const apart = new AtRule({ name: 'supports', params: 'not (color: color-mix(in srgb, red 50%, transparent))' });
      apart.append(parent.clone({ nodes: [declaration.clone({ value: older })] }));
      parent.after(apart);
    }
  },
};

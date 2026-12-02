// @vitest-environment node
import { existsSync, readFileSync, readdirSync } from 'node:fs';
import { dirname, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { compile } from '@tailwindcss/node';
import ts from 'typescript';
import { expect, test } from 'vitest';
import { classNameAllowlist } from './classNameAllowlist';

// Tailwind v4 drops a class it cannot generate without a word, so a wrong token (text-muted for text-ink-muted,
// bg-surface for bg-panel) or a class no stylesheet defines renders nothing and every behaviour test stays green. This
// guard collects the static class names the components use and fails on any that neither Tailwind's own compiler
// (over src/index.css, whose @theme block names the colour tokens) nor a `.name` selector in a src stylesheet defines.
//
// A class name counts when it is static text reachable from a className-like JSX attribute: a string, the whole words
// of a template literal, either branch of a condition, the right side of && / || / ??, an array joined into one, and a
// const, object map or function (its returned values) declared in the same file or imported from a relative path.
// Strings in conditions, comparisons and call arguments are values, not classes, and are not collected.

const SRC = resolve(dirname(fileURLToPath(import.meta.url)), '..');

// Tailwind markers that generate no rule of their own: they are read by group-*/peer-* variants.
const MARKERS = new Set(['group', 'peer']);

function filesUnder(dir: string, keep: (name: string) => boolean): string[] {
  return readdirSync(dir, { withFileTypes: true }).flatMap((entry) => {
    const path = join(dir, entry.name);
    if (entry.isDirectory()) return filesUnder(path, keep);
    return keep(entry.name) ? [path] : [];
  });
}

type Use = { file: string; className: string };

class Collector {
  private readonly sources = new Map<string, ts.SourceFile>();
  private readonly visiting = new Set<ts.Node>();

  constructor(private readonly uses: Use[]) {}

  source(path: string): ts.SourceFile {
    let file = this.sources.get(path);
    if (!file) {
      file = ts.createSourceFile(
        path,
        readFileSync(path, 'utf8'),
        ts.ScriptTarget.Latest,
        true,
        ts.ScriptKind.TSX,
      );
      this.sources.set(path, file);
    }
    return file;
  }

  scan(path: string) {
    const file = this.source(path);
    const visit = (node: ts.Node) => {
      if (
        ts.isJsxAttribute(node) &&
        /^(className|[a-z][A-Za-z]*ClassName)$/.test(node.name.getText(file))
      ) {
        const value = node.initializer;
        if (value && ts.isStringLiteral(value)) this.add(path, value.text);
        else if (value && ts.isJsxExpression(value) && value.expression)
          this.value(path, value.expression);
      }
      ts.forEachChild(node, visit);
    };
    visit(file);
  }

  private add(path: string, text: string) {
    for (const className of text.split(/\s+/).filter(Boolean))
      this.uses.push({ file: path, className });
  }

  // Collects the class names an expression can evaluate to, attributing them to the file that holds the text.
  private value(path: string, node: ts.Node) {
    if (this.visiting.has(node)) return;
    this.visiting.add(node);
    try {
      this.valueOf(path, node);
    } finally {
      this.visiting.delete(node);
    }
  }

  private valueOf(path: string, node: ts.Node) {
    if (ts.isStringLiteral(node) || ts.isNoSubstitutionTemplateLiteral(node))
      return this.add(path, node.text);
    if (ts.isTemplateExpression(node)) {
      // Only whole words: `text-${tone}` leaves `text-`, which is half a class name and is dropped.
      const parts = [node.head.text, ...node.templateSpans.map((span) => span.literal.text)];
      parts.forEach((part, i) => {
        const words = part.split(/(\s+)/);
        if (i > 0) words.shift();
        if (i < parts.length - 1) words.pop();
        this.add(path, words.join(''));
      });
      for (const span of node.templateSpans) this.value(path, span.expression);
      return;
    }
    if (
      ts.isParenthesizedExpression(node) ||
      ts.isAsExpression(node) ||
      ts.isSatisfiesExpression(node) ||
      ts.isNonNullExpression(node)
    )
      return this.value(path, node.expression);
    if (ts.isConditionalExpression(node)) {
      this.value(path, node.whenTrue);
      return this.value(path, node.whenFalse);
    }
    if (ts.isBinaryExpression(node)) {
      const op = node.operatorToken.kind;
      if (op === ts.SyntaxKind.AmpersandAmpersandToken) return this.value(path, node.right);
      if (
        op === ts.SyntaxKind.BarBarToken ||
        op === ts.SyntaxKind.QuestionQuestionToken ||
        op === ts.SyntaxKind.PlusToken
      ) {
        this.value(path, node.left);
        return this.value(path, node.right);
      }
      return;
    }
    if (ts.isArrayLiteralExpression(node)) {
      for (const element of node.elements)
        this.value(path, ts.isSpreadElement(element) ? element.expression : element);
      return;
    }
    if (ts.isObjectLiteralExpression(node)) {
      for (const property of node.properties) {
        if (ts.isPropertyAssignment(property)) this.value(path, property.initializer);
        else if (ts.isShorthandPropertyAssignment(property)) this.value(path, property.name);
      }
      return;
    }
    if (ts.isCallExpression(node)) {
      // [...].filter(Boolean).join(' ') and friends: the classes are in the receiver.
      if (ts.isPropertyAccessExpression(node.expression)) {
        if (['join', 'filter', 'trim', 'concat'].includes(node.expression.name.text))
          this.value(path, node.expression.expression);
        return;
      }
      if (ts.isIdentifier(node.expression)) this.identifier(path, node.expression);
      return;
    }
    if (ts.isPropertyAccessExpression(node)) {
      for (const target of this.objects(path, node.expression)) {
        const property = this.property(target, node.name.text);
        if (property) this.value(target.path, property);
      }
      return;
    }
    if (ts.isElementAccessExpression(node)) {
      for (const target of this.objects(path, node.expression))
        this.value(target.path, target.node);
      return;
    }
    if (ts.isIdentifier(node)) return this.identifier(path, node);
    if (ts.isArrowFunction(node) || ts.isFunctionExpression(node) || ts.isFunctionDeclaration(node))
      return this.returns(path, node);
  }

  private property(
    target: { path: string; node: ts.ObjectLiteralExpression },
    name: string,
  ): ts.Expression | null {
    const file = this.source(target.path);
    const found = target.node.properties.find(
      (p): p is ts.PropertyAssignment =>
        ts.isPropertyAssignment(p) && p.name.getText(file).replace(/['"]/g, '') === name,
    );
    return found?.initializer ?? null;
  }

  // The object literals an expression can stand for: a const map, an entry of one (MAP[key]), or a named property.
  private objects(
    path: string,
    node: ts.Node,
    depth = 0,
  ): { path: string; node: ts.ObjectLiteralExpression }[] {
    if (depth > 8) return [];
    while (
      ts.isAsExpression(node) ||
      ts.isSatisfiesExpression(node) ||
      ts.isParenthesizedExpression(node)
    )
      node = node.expression;
    if (ts.isObjectLiteralExpression(node)) return [{ path, node }];
    if (ts.isIdentifier(node)) {
      const found = this.declaration(path, node.text);
      return found ? this.objects(found.path, found.node, depth + 1) : [];
    }
    if (ts.isElementAccessExpression(node))
      return this.objects(path, node.expression, depth + 1).flatMap((target) =>
        target.node.properties.flatMap((p) =>
          ts.isPropertyAssignment(p) ? this.objects(target.path, p.initializer, depth + 1) : [],
        ),
      );
    if (ts.isPropertyAccessExpression(node))
      return this.objects(path, node.expression, depth + 1).flatMap((target) => {
        const property = this.property(target, node.name.text);
        return property ? this.objects(target.path, property, depth + 1) : [];
      });
    return [];
  }

  private identifier(path: string, node: ts.Identifier) {
    const found = this.declaration(path, node.text);
    if (found) this.value(found.path, found.node);
  }

  private returns(path: string, fn: ts.FunctionLikeDeclaration) {
    if (!fn.body) return;
    if (!ts.isBlock(fn.body)) return this.value(path, fn.body);
    const visit = (node: ts.Node) => {
      if (ts.isReturnStatement(node) && node.expression) this.value(path, node.expression);
      else if (!ts.isFunctionLike(node)) ts.forEachChild(node, visit);
    };
    ts.forEachChild(fn.body, visit);
  }

  // The const initializer or function a name stands for in a file: declared there, or imported from a relative path.
  private declaration(path: string, name: string): { path: string; node: ts.Node } | null {
    const file = this.source(path);
    let found: ts.Node | null = null;
    let imported: { from: string; name: string } | null = null;
    const visit = (node: ts.Node) => {
      if (found) return;
      if (
        ts.isVariableDeclaration(node) &&
        ts.isIdentifier(node.name) &&
        node.name.text === name &&
        node.initializer
      ) {
        const list = node.parent;
        if (ts.isVariableDeclarationList(list) && list.flags & ts.NodeFlags.Const)
          found = node.initializer;
      } else if (ts.isFunctionDeclaration(node) && node.name?.text === name) found = node;
      else if (ts.isImportDeclaration(node) && ts.isStringLiteral(node.moduleSpecifier)) {
        const named = node.importClause?.namedBindings;
        if (named && ts.isNamedImports(named))
          for (const element of named.elements)
            if (element.name.text === name)
              imported = {
                from: node.moduleSpecifier.text,
                name: (element.propertyName ?? element.name).text,
              };
      }
      ts.forEachChild(node, visit);
    };
    visit(file);
    if (found) return { path, node: found };
    const source = imported as { from: string; name: string } | null;
    if (!source || !source.from.startsWith('.')) return null;
    const base = resolve(dirname(path), source.from);
    const target = ['.ts', '.tsx', '/index.ts', '/index.tsx']
      .map((ext) => base + ext)
      .find(existsSync);
    return target ? this.declaration(target, source.name) : null;
  }
}

function usedClassNames(): Use[] {
  const uses: Use[] = [];
  const collector = new Collector(uses);
  for (const path of filesUnder(
    SRC,
    (name) => name.endsWith('.tsx') && !/\.(spec|test)\.tsx$/.test(name),
  ))
    collector.scan(path);
  return uses.map((use) => ({ ...use, file: relative(SRC, use.file).replaceAll('\\', '/') }));
}

function stylesheetClasses(): Set<string> {
  const names = new Set<string>();
  for (const path of filesUnder(SRC, (name) => name.endsWith('.css'))) {
    const css = readFileSync(path, 'utf8').replace(/\/\*[\s\S]*?\*\//g, '');
    for (const match of css.matchAll(/\.(-?[_a-zA-Z][_a-zA-Z0-9-]*)/g)) names.add(match[1]);
    for (const match of css.matchAll(/@utility\s+([_a-zA-Z][_a-zA-Z0-9-]*)/g)) names.add(match[1]);
  }
  return names;
}

// CSS.escape (CSSOM spec), which Tailwind follows when it writes a class into a selector.
function cssEscape(value: string): string {
  let out = '';
  for (let i = 0; i < value.length; i++) {
    const ch = value[i];
    const code = value.charCodeAt(i);
    if (code === 0) out += '�';
    else if (
      (code >= 1 && code <= 31) ||
      code === 127 ||
      (/[0-9]/.test(ch) && (i === 0 || (i === 1 && value[0] === '-')))
    )
      out += `\\${code.toString(16)} `;
    else if (i === 0 && ch === '-' && value.length === 1) out += `\\${ch}`;
    else if (code >= 128 || /[-_a-zA-Z0-9]/.test(ch)) out += ch;
    else out += `\\${ch}`;
  }
  return out;
}

// The class names Tailwind cannot generate a rule for from src/index.css.
async function unknownToTailwind(candidates: string[]): Promise<Set<string>> {
  const compiler = await compile(readFileSync(join(SRC, 'index.css'), 'utf8'), {
    base: SRC,
    onDependency: () => {},
  });
  const css = compiler.build(candidates);
  const selectors = new Set(
    [...css.matchAll(/\.((?:\\.|[^\s.,:{>+~[)(]|\\:)+)/g)].map((m) => m[1]),
  );
  return new Set(candidates.filter((name) => !selectors.has(cssEscape(name))));
}

async function unknownUses(uses: Use[]): Promise<Use[]> {
  const defined = stylesheetClasses();
  const candidates = [...new Set(uses.map((use) => use.className))].filter(
    (name) => !defined.has(name) && !MARKERS.has(name),
  );
  const unknown = await unknownToTailwind(candidates);
  return uses.filter((use) => unknown.has(use.className));
}

const key = (file: string, className: string) => `${file} ${className}`;

test('classNames_WhenComponentsUseAClass_ShouldBeOneTailwindOrAStylesheetDefines', async () => {
  const counts = new Map<string, number>();
  for (const use of await unknownUses(usedClassNames()))
    counts.set(key(use.file, use.className), (counts.get(key(use.file, use.className)) ?? 0) + 1);

  const allowed = new Map(
    classNameAllowlist.map((entry) => [key(entry.file, entry.className), entry.count]),
  );
  const problems = [...new Set([...counts.keys(), ...allowed.keys()])]
    .filter((k) => (counts.get(k) ?? 0) !== (allowed.get(k) ?? 0))
    .map((k) => {
      const [file, className] = k.split(' ');
      const used = counts.get(k) ?? 0;
      const listed = allowed.get(k);
      return listed === undefined
        ? `${file}: unknown class "${className}" (${used}x): no Tailwind utility or src stylesheet defines it`
        : `${file}: "${className}" is used ${used}x but classNameAllowlist.ts lists ${listed}: update the count`;
    })
    .sort();

  expect(problems).toEqual([]);
}, 60_000);

test('classNames_WhenATokenIsMisnamed_ShouldReportIt', async () => {
  const uses = [
    'bg-panel',
    'text-ink-muted',
    'hover:bg-signal-soft',
    'touch:hidden',
    'w-[12rem]',
    'btn',
    'group',
  ].map((className) => ({ file: 'ok.tsx', className }));
  const wrong = ['text-muted', 'bg-warn', 'bg-surface', 'ghost'].map((className) => ({
    file: 'bad.tsx',
    className,
  }));

  const unknown = await unknownUses([...uses, ...wrong]);

  expect(unknown).toEqual(wrong);
}, 60_000);

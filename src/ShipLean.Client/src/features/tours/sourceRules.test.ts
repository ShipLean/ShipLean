import ts from 'typescript';
import { expect, test } from 'vitest';

// Guard rail for the tour code: driver.js stays inside features/tours and out of the first bundle, and seen state stays
// on the server. (Vite leaves this file out of its own glob, so the bad samples below don't trip it.)
const sources = import.meta.glob<string>('/src/**/*.{ts,tsx}', {
  eager: true,
  query: '?raw',
  import: 'default',
});

const toursFolder = '/src/features/tours/';
const isDriver = (specifier: string) => /^driver\.js($|\/)/.test(specifier);
const browserStores = ['localStorage', 'sessionStorage'];

// What a node loads from driver.js, and whether that is part of the module graph at load time. `import type` is erased;
// anything else, its stylesheet too, is loaded with import().
function driverImport(node: ts.Node): { isStatic: boolean } | undefined {
  let specifier: ts.Node | undefined;
  let isStatic = false;
  if (ts.isImportDeclaration(node)) {
    specifier = node.moduleSpecifier;
    isStatic = node.importClause?.phaseModifier !== ts.SyntaxKind.TypeKeyword;
  } else if (ts.isExportDeclaration(node)) {
    specifier = node.moduleSpecifier;
    isStatic = !node.isTypeOnly;
  } else if (ts.isCallExpression(node)) {
    const { expression } = node;
    const loads =
      expression.kind === ts.SyntaxKind.ImportKeyword ||
      (ts.isIdentifier(expression) && expression.text === 'require');
    if (loads) specifier = node.arguments[0];
  } else if (ts.isImportTypeNode(node) && ts.isLiteralTypeNode(node.argument)) {
    specifier = node.argument.literal;
  }
  if (!specifier || !ts.isStringLiteralLike(specifier) || !isDriver(specifier.text)) return;
  return { isStatic };
}

function sourceProblems(path: string, text: string): string[] {
  const inTours = path.startsWith(toursFolder);
  const problems: string[] = [];
  const visit = (node: ts.Node) => {
    const found = driverImport(node);
    if (found && !inTours) problems.push(`${path}: imports driver.js outside features/tours`);
    if (found?.isStatic) problems.push(`${path}: imports driver.js statically`);
    if (
      inTours &&
      (ts.isIdentifier(node) || ts.isStringLiteralLike(node)) &&
      browserStores.includes(node.text)
    )
      problems.push(`${path}: uses ${node.text}`);
    ts.forEachChild(node, visit);
  };
  // Parsing every file takes seconds; only these can break a rule.
  if (/driver\.js|localStorage|sessionStorage/.test(text))
    visit(ts.createSourceFile(path, text, ts.ScriptTarget.Latest));
  return problems;
}

test('sources_ShouldKeepTheTourRules', () => {
  expect(Object.keys(sources)).toContain('/src/features/tours/registry.ts');

  expect(Object.entries(sources).flatMap(([path, text]) => sourceProblems(path, text))).toEqual([]);
});

const inside = '/src/features/tours/runner.ts';
const outside = '/src/features/board/Board.tsx';

test.each([
  "const d = await import('driver.js');",
  "await import('driver.js/dist/driver.css');",
  "import type { Driver } from 'driver.js';",
  "type Lib = typeof import('driver.js');",
  "const d = require('driver.js');",
])('sourceProblems_WhenDriverIsImportedOutsideTours_ShouldReportIt %s', (code) => {
  expect(sourceProblems(outside, code)).toEqual([
    `${outside}: imports driver.js outside features/tours`,
  ]);
});

test.each([
  "import { driver } from 'driver.js';",
  "import { type Driver } from 'driver.js';",
  "import * as lib from 'driver.js';",
  "import 'driver.js';",
  "export { driver } from 'driver.js';",
  "import 'driver.js/dist/driver.css';",
])('sourceProblems_WhenDriverIsImportedStatically_ShouldReportIt %s', (code) => {
  expect(sourceProblems(inside, code)).toEqual([`${inside}: imports driver.js statically`]);
});

test.each([
  "const d = await import('driver.js');",
  "await import('driver.js/dist/driver.css');",
  "import type { Driver } from 'driver.js';",
  "// import { driver } from 'driver.js'; localStorage",
])('sourceProblems_WhenTheUseInsideToursIsAllowed_ShouldFindNone %s', (code) => {
  expect(sourceProblems(inside, code)).toEqual([]);
});

test('sourceProblems_WhenTheStylesheetIsImportedStaticallyOutsideTours_ShouldReportBoth', () => {
  expect(sourceProblems(outside, "import 'driver.js/dist/driver.css';")).toEqual([
    `${outside}: imports driver.js outside features/tours`,
    `${outside}: imports driver.js statically`,
  ]);
});

test.each([
  ["localStorage.setItem('seen', '1');", 'localStorage'],
  ["window.sessionStorage.getItem('seen');", 'sessionStorage'],
  ["window['localStorage'].clear();", 'localStorage'],
])('sourceProblems_WhenToursUseBrowserStorage_ShouldReportIt %s', (code, store) => {
  expect(sourceProblems(inside, code)).toEqual([`${inside}: uses ${store}`]);
});

test('sourceProblems_WhenStorageIsUsedOutsideTours_ShouldFindNone', () => {
  expect(sourceProblems(outside, "localStorage.getItem('theme');")).toEqual([]);
});

import { describe, expect, it } from 'vitest';
import { codeLanguage, isCodeFile } from './codeFiles';

describe('codeLanguage', () => {
  it('colours scripts and source', () => {
    expect(codeLanguage('greet.py')).toBe('python');
    expect(codeLanguage('build.sh')).toBe('zsh');
    expect(codeLanguage('Build.BASH')).toBe('zsh');
    expect(codeLanguage('Program.cs')).toBe('csharp');
    expect(codeLanguage('Dockerfile')).toBe('dockerfile');
    expect(codeLanguage('app.tsx')).toBe('tsx');
  });

  it('leaves data, documents and unknown files to download', () => {
    expect(isCodeFile('funnel-oct.csv')).toBe(false);
    expect(isCodeFile('notes.txt')).toBe(false);
    expect(isCodeFile('contract.pdf')).toBe(false);
    expect(isCodeFile('app.log')).toBe(false);
    expect(isCodeFile('page.html')).toBe(false);
    expect(isCodeFile('README.md')).toBe(false);
  });
});

// The client's lint (agents/docs/development/readability.md): the size and nesting limits of the code, no `any`,
// and simple templates. Run with `npm run lint`.
import angular from 'angular-eslint';
import { defineConfig } from 'eslint/config';
import tseslint from 'typescript-eslint';

const level = 'error';

export default defineConfig(
    { ignores: ['dist/**', '.angular/**', 'node_modules/**', 'public/**'] },
    {
        files: ['src/**/*.ts'],
        extends: [tseslint.configs.base, ...angular.configs.tsRecommended],
        processor: angular.processInlineTemplates,
        rules: {
            'max-len': [level, { code: 120, ignoreUrls: true, ignoreRegExpLiterals: true }],
            'max-lines': [level, { max: 400 }],
            'max-lines-per-function': [level, { max: 60 }],
            'max-depth': [level, 3],
            'max-params': [level, 5],
            complexity: [level, 25],
            '@typescript-eslint/no-explicit-any': level,
            '@typescript-eslint/no-non-null-assertion': level,
        },
    },
    {
        files: ['src/**/*.spec.ts', 'src/testing/**/*.ts'],
        rules: {
            'max-lines': [level, { max: 800 }],
            'max-lines-per-function': 'off',
            '@typescript-eslint/no-non-null-assertion': 'off',
        },
    },
    {
        files: ['src/**/*.html'],
        extends: [...angular.configs.templateRecommended],
        rules: {
            '@angular-eslint/template/no-call-expression': 'off',
            '@angular-eslint/template/conditional-complexity': [level, { maxComplexity: 4 }],
            '@angular-eslint/template/cyclomatic-complexity': 'off',
        },
    },
);

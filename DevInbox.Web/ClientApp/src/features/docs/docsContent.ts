export type DocName = 'public' | 'guide';

export const DEFAULT_DOCS_LANGUAGE = 'en';

/**
 * Markdown sources live in `content/<language>/<doc>.md`. Adding a language is just adding a folder
 * with the same file names (e.g. `content/pl/guide.md`); missing files fall back to English.
 */
const sources = import.meta.glob('./content/*/*.md', {
  query: '?raw',
  import: 'default',
}) as Record<string, () => Promise<string>>;

const pathFor = (language: string, doc: DocName) => `./content/${language}/${doc}.md`;

/** Preferred language from the browser, reduced to its primary subtag ("pl-PL" → "pl"). */
export const detectDocsLanguage = (): string =>
  (typeof navigator !== 'undefined' ? navigator.language : DEFAULT_DOCS_LANGUAGE).split('-')[0].toLowerCase();

export const loadDoc = async (doc: DocName, language: string = detectDocsLanguage()): Promise<string> => {
  const loader = sources[pathFor(language, doc)] ?? sources[pathFor(DEFAULT_DOCS_LANGUAGE, doc)];
  return loader();
};

/** GitHub-style heading slug, used for in-page anchors such as `#integration-guide`. */
export const slugify = (text: string): string =>
  text
    .toLowerCase()
    .trim()
    .replace(/[^\p{L}\p{N}\s-]/gu, '')
    .replace(/\s+/g, '-');

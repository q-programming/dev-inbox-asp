import { describe, expect, it } from 'vitest';
import { loadDoc, slugify } from './docsContent';

describe('docsContent', () => {
  it('slugifies headings like GitHub anchors', () => {
    expect(slugify('Integration Guide')).toBe('integration-guide');
  });

  it('falls back to English for an unsupported language', async () => {
    const english = await loadDoc('guide', 'en');

    expect(await loadDoc('guide', 'xx')).toBe(english);
    expect(english).toContain('## Integration Guide');
  });
});

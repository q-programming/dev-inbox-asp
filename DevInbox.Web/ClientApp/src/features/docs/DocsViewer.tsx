import { useEffect, useMemo, useState, type ReactNode } from 'react';
import { useLocation, Link as RouterLink } from 'react-router-dom';
import Box from '@mui/material/Box';
import CircularProgress from '@mui/material/CircularProgress';
import Link from '@mui/material/Link';
import Typography from '@mui/material/Typography';
import ReactMarkdown, { type Components } from 'react-markdown';
import remarkGfm from 'remark-gfm';
import { loadDoc, slugify, type DocName } from './docsContent';

const textOf = (node: ReactNode): string =>
  typeof node === 'string'
    ? node
    : Array.isArray(node)
      ? node.map(textOf).join('')
      : '';

const heading =
  (variant: 'h4' | 'h5' | 'h6') =>
  ({ children }: { children?: ReactNode }) => (
    <Typography
      id={slugify(textOf(children))}
      variant={variant}
      component={variant === 'h4' ? 'h1' : variant === 'h5' ? 'h2' : 'h3'}
      sx={{ fontWeight: 700, mt: variant === 'h4' ? 0 : 3, mb: 1.5, scrollMarginTop: 80 }}
    >
      {children}
    </Typography>
  );

const DocLink: Components['a'] = ({ href = '', children }) =>
  href.startsWith('/') ? (
    <Link component={RouterLink} to={href}>
      {children}
    </Link>
  ) : (
    <Link href={href}>{children}</Link>
  );

const components: Components = {
  h1: heading('h4'),
  h2: heading('h5'),
  h3: heading('h6'),
  ['a']: DocLink,
};

const sx = {
  lineHeight: 1.7,
  '& p, & li': { fontSize: '0.95rem' },
  '& table': { borderCollapse: 'collapse', my: 2, width: '100%' },
  '& th, & td': { border: 1, borderColor: 'divider', px: 1.5, py: 0.75, textAlign: 'left', fontSize: '0.875rem' },
  '& th': { bgcolor: 'action.hover' },
  '& code': {
    fontFamily: '"JetBrains Mono", monospace',
    fontSize: '0.8rem',
    px: 0.5,
    borderRadius: 0.5,
    bgcolor: 'action.hover',
  },
} as const;

interface DocsViewerProps {
  doc: DocName;
}

/** Renders one of the markdown help documents and scrolls to the `#anchor` in the URL. */
const DocsViewer = ({ doc }: DocsViewerProps) => {
  const [markdown, setMarkdown] = useState<string>();
  const { hash } = useLocation();

  useEffect(() => {
    let cancelled = false;
    loadDoc(doc).then((text) => !cancelled && setMarkdown(text));
    return () => {
      cancelled = true;
    };
  }, [doc]);

  useEffect(() => {
    if (markdown && hash) {
      document.getElementById(decodeURIComponent(hash.slice(1)))?.scrollIntoView();
    }
  }, [markdown, hash]);

  const content = useMemo(
    () => (
      <ReactMarkdown remarkPlugins={[remarkGfm]} components={components}>
        {markdown ?? ''}
      </ReactMarkdown>
    ),
    [markdown],
  );

  if (!markdown) {
    return (
      <Box sx={{ display: 'flex', justifyContent: 'center', py: 6 }}>
        <CircularProgress size={28} />
      </Box>
    );
  }

  return (
    <Box data-testid={`docs-${doc}`} sx={sx}>
      {content}
    </Box>
  );
};

export default DocsViewer;

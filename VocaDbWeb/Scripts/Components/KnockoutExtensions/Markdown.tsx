import React from 'react';
import ReactMarkdown from 'react-markdown';
import remarkBreaks from 'remark-breaks';
import gfm from 'remark-gfm';

interface MarkdownProps {
	children: string;
}

export const Markdown = ({ children }: MarkdownProps): React.ReactElement => {
	return (
		<ReactMarkdown
			remarkPlugins={[gfm, remarkBreaks]}
			components={{
				p: ({ node, ...props }): React.ReactElement => (
					// Wrap long words instead of clipping with overflow and truncating (#1921)
					<p css={{ overflowWrap: 'anywhere' }} {...props} />
				),
				// User content, often below the fold.
				img: ({ node, ...props }): React.ReactElement => (
					<img loading="lazy" decoding="async" {...props} />
				),
			}}
		>
			{children}
		</ReactMarkdown>
	);
};

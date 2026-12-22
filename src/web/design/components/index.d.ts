/* Escala design system: component types (documentation, not type-checked).
   Each component's own file is components/<Comp>/<Comp>.d.ts. */

import * as React from 'react';

// ---- Ornament ----
/**
 * The one ornament: a hairline across its container with two palmettes lying
 * on it, traced from the logo's scrollwork, in currentColor. A divider between
 * two parts of a page. Never a border, never a pattern; use it sparingly.
 */
export interface OrnamentProps extends Omit<React.HTMLAttributes<HTMLSpanElement>, 'children'> {
  /** The palmettes' height: sm 16px, md 22px, lg 32px. The hairline always spans the container. @default 'md' */
  size?: 'sm' | 'md' | 'lg';
  /** The ink: faint, warm, secondary, or inherit to take the parent's colour. @default 'faint' */
  tone?: 'faint' | 'warm' | 'secondary' | 'inherit';
  /** An accessible name when the ornament stands for something. Without one it is decorative and hidden from assistive tech. */
  label?: string;
}

export function Ornament(props: OrnamentProps): JSX.Element;

// ---- Button ----
/**
 * An action the reader takes. `variant` names the kind of action: primary is
 * the one action the screen is for (one per screen), secondary any other,
 * quiet one inside dense chrome, danger one that takes something away (the
 * primary in carmine), link an action written as a sentence. An icon-only
 * button is the same button made square: `icon` and `label`, no children.
 */
export interface ButtonOwnProps {
  /** The kind of action. @default 'primary' */
  variant?: 'primary' | 'secondary' | 'quiet' | 'danger' | 'link';
  /** Control height: sm 32px, md 36px, lg 44px. On a touch screen every size is 44px. @default 'md' */
  size?: 'sm' | 'md' | 'lg';
  /** Stretch to fill the container's width. */
  block?: boolean;
  /** Icon node rendered before the label. */
  leftIcon?: React.ReactNode;
  /** Icon node rendered after the label. */
  rightIcon?: React.ReactNode;
  /** Icon-only: the glyph. With no children the button is square. */
  icon?: React.ReactNode;
  /** Icon-only: the accessible name and the tooltip. Required when `icon` is set without children. */
  label?: string;
  disabled?: boolean;
  children?: React.ReactNode;
}

/**
 * Two elements, and the contract says so: without `href` it is a <button>;
 * with `href` it renders a DSLink and takes anchor attributes. A disabled
 * Button stays a <button> even with `href`.
 */
export type ButtonProps =
  | (ButtonOwnProps & Omit<React.ButtonHTMLAttributes<HTMLButtonElement>, keyof ButtonOwnProps> & { href?: undefined })
  | (ButtonOwnProps & Omit<React.AnchorHTMLAttributes<HTMLAnchorElement>, keyof ButtonOwnProps> & { href: string });

export function Button(props: ButtonProps): JSX.Element;

// ---- Document ----
/**
 * A document: a thing laid on the marble to be read, in one column, in the
 * reading face. The head names it; the body is the document's own text and
 * takes the elements markdown yields; the ornament closes it. Lies flat.
 */
export interface DocumentProps extends Omit<React.HTMLAttributes<HTMLElement>, 'title'> {
  /** What kind of document it is, over the title. Interface register, uppercase. */
  kind?: React.ReactNode;
  /** The document's title. The screen's one h1. */
  title: React.ReactNode;
  /** The values that identify it: a date, a version, a count. Set as a value line. */
  meta?: React.ReactNode;
  /** Where the text comes from, in the reading italic. */
  note?: React.ReactNode;
  /** The body as a string of HTML that is already safe to show, such as rendered markdown. Without it, the body is `children`. */
  html?: string;
  /**
   * An official document of the Association: the address of the Association's
   * mark in cobalt (`mark-cobalt.png`). The document is then a sheet under a
   * cobalt edge with the mark beside its title. Never for our own writing.
   */
  official?: string | null;
  /** Close the document with the ornament. @default true */
  end?: boolean;
  /** The element rendered. @default 'article' */
  as?: keyof JSX.IntrinsicElements;
  /** The body: h2 to h4, p, ul, ol, blockquote, table, hr, a, strong, em, img. */
  children?: React.ReactNode;
}

export function Document(props: DocumentProps): JSX.Element;

// ---- Composer ----
/**
 * One raised sheet to write in: the writing area, a quiet line of note and the
 * send mark share it. It grows with the text, sends on Ctrl or Cmd + Enter,
 * and clears once the text is sent. With `send={false}` it is the sheet alone,
 * for an answer that a button elsewhere on the page carries on. Takes every
 * textarea attribute but `value`; the composer holds its own text.
 */
export interface ComposerProps extends Omit<React.TextareaHTMLAttributes<HTMLTextAreaElement>, 'value' | 'onChange' | 'defaultValue'> {
  /** False leaves out the send mark and the shortcut, and renders a plain sheet, not a form. @default true */
  send?: boolean;
  /** Called with the text as it changes. */
  onChange?: (text: string) => void;
  /** Called with the trimmed text. The box clears unless this answers false or its promise rejects. */
  onSend?: (text: string) => void | boolean | Promise<void | boolean>;
  /** The quiet line at the foot of the sheet. */
  note?: React.ReactNode;
  /** The send mark's accessible name and tooltip. @default 'Send' */
  sendLabel?: string;
  /** The most characters it takes. A count appears over the last tenth. */
  maxLength?: number;
  /** How many lines tall it starts. @default 3 */
  rows?: number;
  /** The text it starts with. */
  defaultValue?: string;
  disabled?: boolean;
}

export function Composer(props: ComposerProps): JSX.Element;

// ---- Options ----
export interface OptionsOption {
  /** What the page gets back when this option is picked. */
  value: string;
  /** The words the reader sees. */
  label: React.ReactNode;
}

export interface OptionsWriteIn {
  /** The line shown while nothing is written. */
  placeholder?: string;
  /** The write-in's accessible name. Defaults to the placeholder. */
  label?: string;
  /** The most characters it takes. @default 200 */
  maxLength?: number;
  /** The text it starts with. */
  defaultValue?: string;
  /** Called with the text as it is written. */
  onChange?: (text: string) => void;
}

/**
 * A list of options to pick from, on one raised sheet. Nothing is drawn
 * between the options and there are no boxes to tick: a picked option takes
 * the cobalt tint and a check at its end. `multiple` picks any; without it,
 * one. The component holds what is picked and reports it through `onChange`.
 */
export interface OptionsProps extends Omit<React.HTMLAttributes<HTMLDivElement>, 'onChange' | 'defaultValue'> {
  options: OptionsOption[];
  /** Pick any number. Without it, pick one. */
  multiple?: boolean;
  /** What is picked to begin with: an array of values with `multiple`, otherwise one value. */
  defaultValue?: string | string[];
  /** Called with what is picked now: an array of values with `multiple`, otherwise one value. */
  onChange?: (value: string | string[]) => void;
  /** `multiple` only. An option that stands alone, set a little apart: picking it clears the rest and the write-in, and picking anything else clears it. */
  none?: OptionsOption;
  /** `multiple` only. A sheet under the list to write another answer on. It adds to the picks; it tints and takes the check once something is written. */
  writeIn?: OptionsWriteIn;
  /** The group's accessible name, when no heading names it through `aria-labelledby`. */
  label?: string;
  /** The inputs' name. One is made when not given. */
  name?: string;
}

export function Options(props: OptionsProps): JSX.Element;

// ---- Contents ----
export interface ContentsItem {
  /** Where the entry goes: a part of this page (`#s33`) or another page. */
  href: string;
  /** The entry's words. A document's own numbering is typed as part of them. */
  label: React.ReactNode;
  /** The entries under this one. One level only. */
  items?: ContentsItem[];
}

/**
 * A contents list: the parts of the thing beside it, each a link. A document's
 * articles and sections, or the pages of a part of the site. The part being
 * read is marked, and so is the entry it sits under. Lies flat.
 */
export interface ContentsProps extends Omit<React.HTMLAttributes<HTMLElement>, 'title'> {
  /** The eyebrow over the list, which also names it to assistive tech. @default 'Contents' */
  title?: React.ReactNode;
  /** The entries, in order, each with the entries under it. */
  items: ContentsItem[];
  /** The `href` of the part being read. */
  current?: string | null;
  /** What follows the list under a rule: what the reader can do with the thing, as links or quiet buttons. */
  children?: React.ReactNode;
}

export function Contents(props: ContentsProps): JSX.Element;

// ---- Brief ----
/**
 * A brief: one thing in a few lines, with the way to its page. An optional
 * small label, the name, a short blurb and a link. Lies flat.
 */
export interface BriefProps extends Omit<React.HTMLAttributes<HTMLDivElement>, 'title'> {
  /** The small line over the name: who, or how it changes. Optional. */
  label?: React.ReactNode;
  /** The name. */
  title: React.ReactNode;
  /** The thing's page. */
  href?: string | null;
  /** The link's words under the blurb, which get an arrow. */
  link?: React.ReactNode;
  /** The blurb: two or three sentences. */
  children?: React.ReactNode;
}

export function Brief(props: BriefProps): JSX.Element;

/**
 * Briefs side by side, in as many columns as fit. With a `title` it is a
 * section of a hub: the heading and a note in a column on the left, under a rule.
 */
export interface BriefsProps extends Omit<React.HTMLAttributes<HTMLElement>, 'title'> {
  /** The section's heading, in a column to the left. */
  title?: React.ReactNode;
  /** A line under the heading on how the briefs relate. */
  note?: React.ReactNode;
  /** The `Brief` elements. */
  children?: React.ReactNode;
}

export function Briefs(props: BriefsProps): JSX.Element;

// ---- Answer ----
export interface AnswerSource {
  /** The document and the place in it: "The Bylaws, Section 7.2, Annual budget". */
  where: React.ReactNode;
  /** Where that place can be read in its document. */
  href?: string;
}

/**
 * An answer: one turn of a conversation with the site. The reader's question
 * sits to the right on a sheet of its own, the answer runs under it in the
 * reading face, and the sources it rests on are listed last, each a link.
 * A conversation is answers one under another.
 */
export interface AnswerProps extends Omit<React.HTMLAttributes<HTMLDivElement>, 'children'> {
  /** The reader's own words, as they wrote them. */
  question: React.ReactNode;
  /** What the answer rests on, in the order it cites them. An answer the documents do not give may have none. */
  sources?: AnswerSource[];
  /** The line over the sources. @default 'Sources' */
  sourcesTitle?: React.ReactNode;
  /** The answer is still being written: one quiet line stands in for it, and the sources wait. */
  pending?: boolean;
  /** The quiet line shown while `pending`. @default 'Reading the documents.' */
  pendingNote?: React.ReactNode;
  /** The answer as a string of HTML that is already safe to show. Without it, the answer is `children`. */
  html?: string;
  /** The answer: paragraphs, with a `Cite` after each statement a source carries. */
  children?: React.ReactNode;
}

export function Answer(props: AnswerProps): JSX.Element;

/** The mark in an answer's text that points at one of its sources. Goes inside an `Answer`. */
export interface CiteProps extends Omit<React.AnchorHTMLAttributes<HTMLAnchorElement>, 'children'> {
  /** Which source, counted from 1. */
  n: number;
}

export function Cite(props: CiteProps): JSX.Element;

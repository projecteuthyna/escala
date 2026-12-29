/* Escala design system: component types (documentation, not type-checked).
   Each component's own file is components/<Comp>/<Comp>.d.ts. */

import * as React from 'react';

// ---- Ornament ----
/**
 * The one ornament: a hairline across its container with two palmettes lying
 * on it, traced from the building's scrollwork, in currentColor. A divider
 * between two parts of a page, or between two days of a conversation.
 */
export interface OrnamentProps extends Omit<React.HTMLAttributes<HTMLSpanElement>, 'children'> {
  /** The palmettes' height: sm 16px, md 22px, lg 32px. The hairline always spans the container. @default 'md' */
  size?: 'sm' | 'md' | 'lg';
  /** The ink: faint, quiet, accent, warm, secondary, or inherit to take the parent's colour. Quiet and accent draw the hairline a step lighter than the palmettes. @default 'faint' */
  tone?: 'faint' | 'quiet' | 'accent' | 'warm' | 'secondary' | 'inherit';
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
  /** The corners: square is the usual one; pill has round ends, for the actions on an app's front and a profile. @default 'square' */
  shape?: 'square' | 'pill';
  /** Makes it a button that stays pressed, and says whether it is. Pair it with `secondary`. */
  pressed?: boolean;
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
 * for an answer that a button elsewhere on the page carries on. With `line`
 * it is the line a conversation is written on: one round line that grows, a
 * round send beside it, and Enter sends. Takes every
 * textarea attribute but `value`; the composer holds its own text.
 */
export interface ComposerProps extends Omit<React.TextareaHTMLAttributes<HTMLTextAreaElement>, 'value' | 'onChange' | 'defaultValue'> {
  /** False leaves out the send mark and the shortcut, and renders a plain sheet, not a form. @default true */
  send?: boolean;
  /** One round line for a conversation, with a round send beside it. Enter sends; Shift and Enter starts a new line. */
  line?: boolean;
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
  /** A quiet line under the label, saying what picking it means. */
  line?: React.ReactNode;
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

// ---- Choices ----
export interface ChoicesChoice {
  /** The row's name: what choosing it does, in a few words. */
  title: React.ReactNode;
  /** One line under the title, saying what happens next. */
  line?: React.ReactNode;
  /** Where the row leads. With it the row is a link. */
  href?: string;
  /** Called when the row is chosen. Without `href` the row is a button. */
  onClick?: (event: React.MouseEvent) => void;
}

/**
 * Ways on from a page, each a raised row that leads to a page of its own: a
 * title, a line under it and a chevron at its end. Nothing is picked and
 * nothing changes in place. To pick from a list and stay, use Options.
 */
export interface ChoicesProps extends React.HTMLAttributes<HTMLDivElement> {
  choices: ChoicesChoice[];
  /** The group's accessible name, when no heading names it through `aria-labelledby`. */
  label?: string;
}

export function Choices(props: ChoicesProps): JSX.Element;

// ---- Ask ----
/**
 * One question, answered in one line. The question is the page's own words
 * above it; this is the line to answer on, with a round send mark at its end.
 * The placeholder says what to write. For an answer of more than a line, use
 * the Composer; for several things kept on a page of settings, use Field.
 */
export interface AskProps extends Omit<React.InputHTMLAttributes<HTMLInputElement>, 'value' | 'onChange' | 'defaultValue'> {
  /** Called with the trimmed answer. The line is held while a returned promise is pending, and the answer stays in place after. */
  onSend?: (text: string) => void | Promise<unknown>;
  /** Called with the text as it changes. */
  onChange?: (text: string) => void;
  /** The send mark's accessible name and tooltip. @default 'Send' */
  sendLabel?: string;
  /** The most characters it takes. @default 200 */
  maxLength?: number;
  /** The text it starts with. */
  defaultValue?: string;
}

export function Ask(props: AskProps): JSX.Element;

// ---- Field ----
/**
 * A line to type on, where a form is the right thing: a label over a raised
 * field and a quiet hint under it. For something a person keeps and comes
 * back to change. A single question asked once is an Ask, not a Field.
 */
/** `className` and `style` go onto the field as a whole; everything else goes onto the input. */
export interface FieldProps extends React.InputHTMLAttributes<HTMLInputElement> {
  /** The words over the field. Without them, give `aria-label`. */
  label?: React.ReactNode;
  /** A quiet line under the field: what the value is used for, or who sees it. */
  hint?: React.ReactNode;
  /** A code read off a letter or an email: centered capitals, spaced wide, with the keyboard's one-time-code help. */
  code?: boolean;
  /** Things already chosen, inside the field ahead of the line being typed: Chips. */
  before?: React.ReactNode;
}

export function Field(props: FieldProps): JSX.Element;

// ---- Switch ----
/**
 * Something that is on or off, and takes effect as it is pressed: its name, a
 * quiet line saying what is so now, and a switch at the end of the row. The
 * whole row is the target. Everything not listed goes onto the control.
 */
export interface SwitchProps extends Omit<React.InputHTMLAttributes<HTMLInputElement>, 'onChange' | 'type' | 'role'> {
  /** What is on or off. Without it, give `aria-label`. */
  label?: React.ReactNode;
  /** A quiet line under the label, saying what is so now. Change it with the state. */
  line?: React.ReactNode;
  /** Whether it is on, when the page holds the state. */
  checked?: boolean;
  /** Whether it starts on, when the switch holds its own state. @default false */
  defaultChecked?: boolean;
  /** Called with whether it is on now. */
  onChange?: (on: boolean) => void;
  /** Onto the row as a whole. */
  className?: string;
  /** Onto the row as a whole. */
  style?: React.CSSProperties;
}

export function Switch(props: SwitchProps): JSX.Element;

// ---- Facts ----
export interface FactsFact {
  /** The fact's name, in a word or two. */
  label: React.ReactNode;
  /** Its value. */
  value: React.ReactNode;
}

/**
 * What is known about one thing, as names and values: a quiet name in a
 * narrow column, its value beside it, a hairline over each pair.
 */
export interface FactsProps extends React.HTMLAttributes<HTMLDListElement> {
  facts: FactsFact[];
}

export function Facts(props: FactsProps): JSX.Element;

// ---- Tabs ----
export interface TabsTab {
  /** What the page gets back when this tab is picked. */
  value: string;
  /** The part's name. */
  label: React.ReactNode;
  /** How many things are in the part, shown quietly after its name. */
  count?: number;
}

/**
 * The parts of one page, named in a row on a rule. The one being shown is in
 * ink over a cobalt line; the rest are quiet. The page shows the part that
 * goes with what is picked.
 */
export interface TabsProps extends Omit<React.HTMLAttributes<HTMLDivElement>, 'onChange' | 'defaultValue'> {
  tabs: TabsTab[];
  /** The tab shown, when the page holds it. */
  value?: string;
  /** The tab shown to begin with, when the component holds it. Defaults to the first. */
  defaultValue?: string;
  /** Called with the tab picked. */
  onChange?: (value: string) => void;
  /** The row's accessible name. */
  label?: string;
}

export function Tabs(props: TabsProps): JSX.Element;

// ---- Person ----
/**
 * A neighbor as a list shows them: a round mark with their initials, their
 * name, and whatever they chose to show: a line about themselves, their
 * unit, and ways to reach them under a hairline.
 */
export interface PersonProps extends React.HTMLAttributes<HTMLDivElement> {
  /** Their name, as they keep it. */
  name: string;
  /** The letters in the round mark. The name's initials when not given. */
  mark?: string;
  /** Which of the four inks the mark takes. The page gives a person the same one everywhere. @default 'a' */
  hue?: 'a' | 'b' | 'c' | 'd';
  /** A line about them, under the name. */
  line?: React.ReactNode;
  /** Their unit, at the end of the row. */
  unit?: React.ReactNode;
  /** Ways to reach them, each on a line of its own under a hairline. Empty ones are left out. */
  contact?: React.ReactNode[];
  /** Something at the end of the row, such as a link. */
  children?: React.ReactNode;
}

export function Person(props: PersonProps): JSX.Element;

// ---- Avatar ----
/**
 * Who or what a row is about, where there is no picture, in one of four inks.
 * A person is round, with their initials. A room or any other place is a tile
 * with the people glyph.
 */
export interface AvatarProps extends Omit<React.HTMLAttributes<HTMLSpanElement>, 'children'> {
  /** The person's or the place's name. A person's initials are made from it. */
  name?: string;
  /** A person's letters, when not the initials of the name. A tile has none. */
  mark?: string;
  /** The ink. The page gives a person or a room the same one everywhere. @default 'a' */
  hue?: 'a' | 'b' | 'c' | 'd';
  /** Round for a person; a tile for a room or a place. @default 'round' */
  shape?: 'round' | 'tile';
  /** xs 22px, sm 28px, md 40px, lg 76px. @default 'md' */
  size?: 'xs' | 'sm' | 'md' | 'lg';
}

export function Avatar(props: AvatarProps): JSX.Element;

// ---- Badge ----
/** A count, or a dot when there is nothing to count. Lime says new; the figures on it are ink. */
export interface BadgeProps extends React.HTMLAttributes<HTMLSpanElement> {
  /** Lime for what is new, cobalt for a count that is the reader's own, stone for a plain number. @default 'new' */
  tone?: 'new' | 'accent' | 'quiet';
  /** What the count means, for a screen reader: "4 new". */
  label?: string;
  /** The figures. Without them the badge is a dot. */
  children?: React.ReactNode;
}

export function Badge(props: BadgeProps): JSX.Element;

// ---- IconButton ----
/** A round control that is only a glyph: the way back, the one thing a list starts, a close. */
export interface IconButtonProps extends Omit<React.ButtonHTMLAttributes<HTMLButtonElement>, 'children'> {
  /** The glyph, from the system's icons. */
  icon: React.ReactNode;
  /** The accessible name and tooltip. Always given. */
  label: string;
  /** Quiet has no fill; accent is the primary. @default 'quiet' */
  tone?: 'quiet' | 'accent';
  /** sm 32px, md 40px, lg 44px. Under a finger every size is 44px. @default 'md' */
  size?: 'sm' | 'md' | 'lg';
}

export function IconButton(props: IconButtonProps): JSX.Element;

// ---- Search ----
/** A round field to search a list with: a glyph and one line. */
export interface SearchProps extends Omit<React.InputHTMLAttributes<HTMLInputElement>, 'type'> {
  /** The field's accessible name: say what it searches. @default 'Search' */
  label?: string;
  /** @default 'Search' */
  placeholder?: string;
}

export function Search(props: SearchProps): JSX.Element;

// ---- Chip ----
/** Something chosen, shown small: a neighbor picked for an invitation. */
export interface ChipProps extends React.HTMLAttributes<HTMLSpanElement> {
  /** An Avatar at size xs, or a glyph, before the words. */
  leading?: React.ReactNode;
  /** Gives the chip a close, and is called when it is pressed. */
  onRemove?: () => void;
  /** The close's accessible name: "Remove Ada Example". @default 'Remove' */
  removeLabel?: string;
  children?: React.ReactNode;
}

export function Chip(props: ChipProps): JSX.Element;

// ---- Row ----
/** A list of rows, with an optional label over it. */
export interface ListProps extends React.HTMLAttributes<HTMLDivElement> {
  /** The small capitals over the list. */
  label?: React.ReactNode;
  /** The label's heading level. @default 2 */
  level?: 2 | 3 | 4;
  /** Group the rows on one sheet with hairlines between them. */
  card?: boolean;
  /** The rows. Each child becomes one list item. */
  children?: React.ReactNode;
}

/**
 * One row: something at its start, a name or a title with a line under it,
 * and at its end a time, a count, a note or controls. With `onClick` or
 * `href` the whole row is the control.
 */
export interface RowProps extends Omit<React.HTMLAttributes<HTMLElement>, 'title'> {
  /** An Avatar, or a glyph, at the start. */
  leading?: React.ReactNode;
  /** A person's or a place's name, in the reading face. */
  name?: React.ReactNode;
  /** Any other first line, in the interface face. */
  title?: React.ReactNode;
  /** The quiet second line. */
  line?: React.ReactNode;
  /** A time or a date, at the top of the row's end. */
  meta?: React.ReactNode;
  /** A Badge, under the meta. */
  badge?: React.ReactNode;
  /** A quiet word at the end: "Owner". */
  note?: React.ReactNode;
  /** A chevron at the end: the row leads somewhere. */
  go?: boolean;
  /** Something here is new: the name and the line darken. */
  strong?: boolean;
  /** The row whose thing is open beside the list. */
  current?: boolean;
  /** Let the second line run on, where the row holds controls. */
  wrap?: boolean;
  /** A row that takes something away. */
  tone?: 'critical';
  /** Makes the whole row a link. */
  href?: string;
  /** Makes the whole row a button. */
  onClick?: React.MouseEventHandler<HTMLElement>;
  /** Controls at the end of a row that is not itself one. */
  children?: React.ReactNode;
}

export function List(props: ListProps): JSX.Element;
export function Row(props: RowProps): JSX.Element;

// ---- Menu ----
/**
 * A short menu that opens from a button: the few things a list can start. It
 * closes when something is chosen, on Escape, and on a press outside it.
 */
export interface MenuProps extends React.HTMLAttributes<HTMLDivElement> {
  /** The control that opens it: an IconButton or a Button. */
  button: React.ReactElement;
  /** The menu's accessible name, when the button's is not enough. */
  label?: string;
  /** Which edge of the button the sheet lines up with. @default 'end' */
  align?: 'start' | 'end';
  /** MenuItems. */
  children?: React.ReactNode;
}

export interface MenuItemProps extends Omit<React.ButtonHTMLAttributes<HTMLButtonElement>, 'title' | 'onSelect'> {
  /** A glyph, on a round tint. */
  icon?: React.ReactNode;
  title: React.ReactNode;
  /** A quiet line under the title. */
  line?: React.ReactNode;
  onSelect?: () => void;
}

export function Menu(props: MenuProps): JSX.Element;
export function MenuItem(props: MenuItemProps): JSX.Element;

// ---- Thread ----
/** A conversation as it is read: turns of bubbles, with marks between them. */
export interface ThreadProps extends React.HTMLAttributes<HTMLDivElement> {
  children?: React.ReactNode;
}

/** What one person said in a run. */
export interface TurnProps extends React.HTMLAttributes<HTMLDivElement> {
  /** The reader's own: at the right, in deep cobalt, with no name and no avatar. */
  mine?: boolean;
  /** Who said it, over the bubbles. For a group, and never shown for the reader's own. */
  from?: React.ReactNode;
  /** An Avatar at size sm, beside the last bubble. */
  avatar?: React.ReactNode;
  /** The time, under the last bubble. */
  at?: React.ReactNode;
  /** Bubbles. */
  children?: React.ReactNode;
}

export interface BubbleProps extends React.HTMLAttributes<HTMLParagraphElement> {
  children?: React.ReactNode;
}

/** A mark between turns. */
export interface MarkerProps extends React.HTMLAttributes<HTMLElement> {
  /** A day and what is new are a palmette rule with a label under it; a note is one quiet line. @default 'day' */
  kind?: 'day' | 'new' | 'note';
  children?: React.ReactNode;
}

export function Thread(props: ThreadProps): JSX.Element;
export function Turn(props: TurnProps): JSX.Element;
export function Bubble(props: BubbleProps): JSX.Element;
export function Marker(props: MarkerProps): JSX.Element;

// ---- Scrollwork ----
/**
 * The building's scrollwork at a threshold: where a page is arrived at, where
 * something begins or ends, where there is nothing yet. The upper and lower
 * pieces frame a few words of our own.
 */
export interface ScrollworkProps extends Omit<React.HTMLAttributes<HTMLDivElement>, 'title'> {
  /** Both pieces around the words, or one alone. @default 'both' */
  part?: 'both' | 'top' | 'bottom';
  /** The scrollwork's ink. Reverse is for a charcoal surface, pale for a cobalt one. @default 'ink' */
  tone?: 'ink' | 'faint' | 'reverse' | 'cobalt' | 'pale';
  /** The scrollwork's width in px. 160 or more: below that it fills in. @default 168 */
  width?: number;
  /** A place's name, in marquee capitals. Never the building's own name: the pair around ESCALA is the Association's logo. */
  title?: React.ReactNode;
  /** A line in the reading face's italic. */
  line?: React.ReactNode;
  /** A quiet line in the interface face. */
  note?: React.ReactNode;
  /** Anything else between the two pieces. */
  children?: React.ReactNode;
}

export function Scrollwork(props: ScrollworkProps): JSX.Element;

// ---- Split ----
/**
 * A list beside what is chosen from it, filling the space it is given. Each
 * side scrolls in itself. On a narrow screen it is one side or the other.
 */
export interface SplitProps extends React.HTMLAttributes<HTMLElement> {
  /** The element it is: 'main' when it is the page. @default 'div' */
  as?: keyof JSX.IntrinsicElements;
  /** On a narrow screen, which side is in front. @default 'side' */
  show?: 'side' | 'main';
  /** The side's ground. Marble is the default, since charcoal is the Shell's; a page outside the Shell may put its list on charcoal. @default 'marble' */
  tone?: 'marble' | 'ink';
  /** The list. */
  side: React.ReactNode;
  /** The side's accessible name. */
  sideLabel?: string;
  /** The main pane's accessible name. */
  mainLabel?: string;
  /** The main pane. */
  children?: React.ReactNode;
}

/** A part of a side that scrolls in itself, taking the room that is left. Takes a ref. */
export interface ScrollProps extends React.HTMLAttributes<HTMLDivElement> {
  children?: React.ReactNode;
}

/** The head of the main pane: the way back, what the pane is about, and anything at its end. */
export interface BarProps extends Omit<React.HTMLAttributes<HTMLElement>, 'title'> {
  /** Gives the bar a way back, and is called when it is pressed. */
  onBack?: () => void;
  /** The way back's accessible name: where it goes. @default 'Back' */
  backLabel?: string;
  /** When the way back shows: on narrow screens only, where the list is behind the pane, or always. @default 'narrow' */
  backOn?: 'narrow' | 'always';
  /** An Avatar. */
  leading?: React.ReactNode;
  title?: React.ReactNode;
  /** How the title is set: a label in the interface face, a person's name in the reading face, a room's name in marquee capitals. @default 'label' */
  kind?: 'label' | 'name' | 'place';
  /** A quiet line under the title. */
  line?: React.ReactNode;
  /** Makes what the bar is about a button, leading to its own page. */
  onOpen?: () => void;
  /** That button's accessible name. */
  openLabel?: string;
  /** Controls at the end. */
  children?: React.ReactNode;
}

export function Split(props: SplitProps): JSX.Element;
export const Scroll: React.ForwardRefExoticComponent<ScrollProps & React.RefAttributes<HTMLDivElement>>;
export function Bar(props: BarProps): JSX.Element;

// ---- Shell ----
/**
 * The frame around the site's apps: a charcoal rail down the left edge, or,
 * without room, a charcoal head and a bar of the apps along the bottom. The
 * open app has everything else and scrolls in itself.
 */
export interface ShellProps extends React.HTMLAttributes<HTMLDivElement> {
  /** The word mark in its reverse ink: an <img> of the Brand group's wordmark-small-reverse.svg, the small cut, with the site's name as its alt. */
  mark?: React.ReactNode;
  /** Where the word mark leads. @default '/' */
  homeHref?: string;
  /** The ShellApps, in order. Five at most in the bar. */
  apps?: React.ReactNode;
  /** The accessible name of the list of apps. @default 'Apps' */
  appsLabel?: string;
  /** A ShellAccount for a reader who is signed in, or a Button that signs in. */
  account?: React.ReactNode;
  /** The open app. */
  children?: React.ReactNode;
}

/** One app in the shell: a glyph over its name. A link with `href`, or a button with `onClick`. */
export interface ShellAppProps extends Omit<React.HTMLAttributes<HTMLElement>, 'onClick'> {
  /** A glyph. */
  icon: React.ReactNode;
  /** The app's name: one word. */
  label: React.ReactNode;
  /** A Badge: a count of what is new for the reader, or a dot when there is something new and nothing to count. */
  badge?: React.ReactNode;
  /** The app that is open. @default false */
  current?: boolean;
  href?: string;
  onClick?: (event: React.MouseEvent<HTMLElement>) => void;
}

/** The reader in the shell: their avatar and, with room, their first name. It leads to their account. */
export interface ShellAccountProps extends Omit<React.HTMLAttributes<HTMLElement>, 'onClick'> {
  /** The reader's name. */
  name: string;
  /** The word under the avatar. Their first name when not given. */
  label?: React.ReactNode;
  /** The avatar's ink. @default 'b' */
  hue?: 'a' | 'b' | 'c' | 'd';
  /** The account is what is open. @default false */
  current?: boolean;
  href?: string;
  onClick?: (event: React.MouseEvent<HTMLElement>) => void;
}

export function Shell(props: ShellProps): JSX.Element;
export function ShellApp(props: ShellAppProps): JSX.Element;
export function ShellAccount(props: ShellAccountProps): JSX.Element;

// ---- Band ----
/**
 * The cobalt across the top of an app: its name, the scrollwork, and the
 * Pills for what can be opened at any time. It is how a reader moves within
 * the app; what they came to do is on the Page below it.
 */
export interface BandProps extends Omit<React.HTMLAttributes<HTMLElement>, 'title'> {
  /** The app's name, one word where it can be. With none, the scrollwork stands alone in the middle, as on a profile. */
  title?: React.ReactNode;
  /** What sits across the bottom edge, half on the cobalt and half on the page: a Carousel, or an avatar. */
  over?: React.ReactNode;
  /** Pills. */
  children?: React.ReactNode;
}

export function Band(props: BandProps): JSX.Element;

// ---- Pills ----
/** What can be opened in an app at any time, in a row on the Band. */
export interface PillsProps extends React.HTMLAttributes<HTMLElement> {
  /** The row's accessible name. */
  label?: string;
  /** Pill. */
  children?: React.ReactNode;
}

/** One of them. With `href` it is a link; without, a button. */
export interface PillProps extends Omit<React.HTMLAttributes<HTMLElement>, 'onClick'> {
  /** A glyph. */
  icon?: React.ReactNode;
  /** It is what the page is showing. */
  current?: boolean;
  href?: string;
  onClick?: (event: React.MouseEvent) => void;
  /** Two or three words. */
  children?: React.ReactNode;
}

export function Pills(props: PillsProps): JSX.Element;
export function Pill(props: PillProps): JSX.Element;

// ---- Carousel ----
/**
 * A short row of cards that runs off its edge, the next one peeking in. A
 * round arrow shows on a side while there is more that way. It starts where
 * the card marked as current can be seen.
 */
export interface CarouselProps extends React.HTMLAttributes<HTMLElement> {
  /** The row's accessible name. */
  label?: string;
  /** The left arrow's name. @default 'Previous' */
  previousLabel?: string;
  /** The right arrow's name. @default 'Next' */
  nextLabel?: string;
  /** Cards of one size, such as DateCard. */
  children?: React.ReactNode;
}

export function Carousel(props: CarouselProps): JSX.Element;

// ---- DateCard ----
/**
 * Something with a date, on a raised card: the day, what it is, and one line
 * about it. With `href` it is a link; without, a button.
 */
export interface DateCardProps extends Omit<React.HTMLAttributes<HTMLElement>, 'title' | 'onClick'> {
  /** The month, shortened to three letters. */
  month: string;
  /** The day of the month. Leave it out until it is set, and the month stands alone. */
  day?: number | string;
  /** What it is, in a few words. */
  title: React.ReactNode;
  /** One quiet line: what is open now, or what to know. */
  line?: React.ReactNode;
  /** It is what the page is showing. */
  current?: boolean;
  href?: string;
  onClick?: (event: React.MouseEvent) => void;
}

export function DateCard(props: DateCardProps): JSX.Element;

// ---- Page ----
/**
 * The light page under a Band, about whatever was picked on it. It opens with
 * what the reader can do, has one thing beside that, and then the rest. On a
 * phone they come in that order.
 */
export interface PageProps extends React.HTMLAttributes<HTMLElement> {
  /** The element. @default 'main' */
  as?: React.ElementType;
  /** An Opening. */
  opening?: React.ReactNode;
  /** One Sheet, or a Door, beside the opening where there is room. Without it the page is one column. */
  aside?: React.ReactNode;
  /** The rest of the page. */
  children?: React.ReactNode;
}

export function Page(props: PageProps): JSX.Element;

// ---- Opening ----
/**
 * How a page begins: when it is, what happens in one plain sentence, a line
 * or two about it, and what the reader can do now.
 */
export interface OpeningProps extends Omit<React.HTMLAttributes<HTMLDivElement>, 'title'> {
  /** The headline's level. The Band's title is the h1. @default 'h2' */
  as?: 'h1' | 'h2' | 'h3';
  /** The date in full, or the date and the time. */
  when?: React.ReactNode;
  /** A short sentence with a verb and a full stop. */
  title: React.ReactNode;
  /** One filled Button for what the page is for, and one quieter Button at most. */
  actions?: React.ReactNode;
  /** A link to how it works, for whoever wants it. */
  more?: React.ReactNode;
  /** A sentence or two. */
  children?: React.ReactNode;
}

export function Opening(props: OpeningProps): JSX.Element;

// ---- Sheet ----
/** One thing to do or to look at, lifted off the page on a sheet of its own. */
export interface SheetProps extends Omit<React.HTMLAttributes<HTMLElement>, 'title'> {
  /** The element. @default 'section' */
  as?: React.ElementType;
  /** A question, or what the sheet is. */
  title?: React.ReactNode;
  /** A quiet line at the foot. */
  note?: React.ReactNode;
  children?: React.ReactNode;
}

export function Sheet(props: SheetProps): JSX.Element;

// ---- Door ----
/**
 * The one way from what anyone can see to what is for the people inside. It
 * stands where the private part would be: what is waiting, Sign in, and a
 * quiet way to create an account.
 */
export interface DoorProps extends Omit<React.HTMLAttributes<HTMLElement>, 'title'> {
  /** What is waiting, as a short sentence: "The planting plan is out." */
  title?: React.ReactNode;
  /** A line about it. Leave it out when the title says enough. */
  children?: React.ReactNode;
  /** Where signing in begins. Have it come back to the same page. */
  signInHref?: string | null;
  /** Where creating an account begins. Have it come back to the same page. */
  signUpHref?: string | null;
  onSignIn?: React.MouseEventHandler;
  onSignUp?: React.MouseEventHandler;
  /** For someone who stopped partway through signing up: asks for their invitation, as its link or its code, and nothing else. @default false */
  unfinished?: boolean;
  /** Given what was typed, when `unfinished`: the invitation's whole link, or its code. */
  onCode?: (typed: string) => void;
  /** Why the last one didn't work, in a sentence. */
  problem?: React.ReactNode;
  /** What was typed is being checked. @default false */
  busy?: boolean;
}

export function Door(props: DoorProps): JSX.Element;

import type { CSSProperties, HTMLAttributes, ReactNode, Ref } from 'react';
import type { CardDto, TaskboardViewDto } from '@shiplean/core/api/views';
import { Avatar } from '../../../components/Avatar';
import { Chip } from '../../../components/Chip';
import { EstimateMark } from '../../../components/estimate/EstimateMark';
import { TypeIcon } from '../../../components/TypeIcon';
import { ItemLink } from '../../itemPeek/ItemLink';
import { CardExtraFields } from '../../board/cards/CardExtraFields';
import { ruleCardStyle } from '../../board/cards/cardStyle';
import { taskboardTestIds as ids } from '../testIds';
import { useCardFeatures } from './CardFeatureContext';

// What a task card shows when the board has no setting for tasks.
const ALL_FIELDS = {
  showKey: true,
  showAssignee: true,
  showTags: true,
  showPoints: true,
  showEmptyFields: false,
  extraFields: ['parent'] as string[],
};

/**
 * What a task card looks like: the same markup for the card in its cell and for the copy that follows the pointer while it is
 * dragged. The copy (`preview`) carries no test ids, so a test never sees two of a card. The parent line shows when the rows
 * are people (the card's story is not otherwise on screen) and the task's parent extra is on.
 */
export function TaskCardFace({
  card,
  view,
  showParent,
  preview = false,
  articleRef,
  articleProps,
  style,
  pickUp,
  actions,
}: {
  card: CardDto;
  view: Pick<TaskboardViewDto, 'styleRules' | 'cardFields'>;
  showParent: boolean;
  preview?: boolean;
  articleRef?: Ref<HTMLElement>;
  articleProps?: HTMLAttributes<HTMLElement>;
  style?: CSSProperties;
  /** The Pick up button, or null when the card does not offer it. */
  pickUp?: (() => void) | null;
  /** The task ⋯ button, shown at touch widths. */
  actions?: ReactNode;
}) {
  const fields = view.cardFields.find((f) => f.type === 'task') ?? ALL_FIELDS;
  const rule = view.styleRules.find((r) => r.id === card.styleRuleId);
  const id = (testId: string) => (preview ? undefined : testId);
  const feature = useCardFeatures()?.get(card.parent?.id ?? '');
  return (
    <article
      ref={articleRef}
      {...articleProps}
      role="group"
      aria-label={`${card.title}, ${card.state.name}`}
      data-testid={id(ids.card)}
      data-key={card.key}
      data-state={card.state.id}
      data-style-rule={rule?.id}
      className="paper paper-postit paper-sheet group relative grid min-w-0 grid-cols-[minmax(0,1fr)] gap-1 rounded-[2px] border p-2 [overflow-wrap:break-word]"
      style={{
        ...style,
        ...ruleCardStyle(rule ?? null, 12),
        fontWeight: rule?.bold ? 700 : undefined,
        fontStyle: rule?.italic ? 'italic' : undefined,
        textDecoration: rule?.underline ? 'underline' : undefined,
      }}
    >
      {showParent && fields.extraFields.includes('parent') ? (
        <span
          data-testid={id(ids.cardParent)}
          className="flex items-center gap-1 text-[length:var(--text-xs)] text-ink-muted"
        >
          {card.parent ? (
            <>
              {feature ? (
                <>
                  <TypeIcon type="feature" />
                  <span data-testid={id(ids.cardParentFeature)}>{feature.title}</span>
                  <span aria-hidden>›</span>
                </>
              ) : null}
              <TypeIcon type={card.parent.type.id} />
              {preview ? (
                card.parent.title
              ) : (
                <ItemLink
                  itemKey={card.parent.key}
                  className="hover:underline touch:flex touch:min-h-[var(--touch-target)] touch:items-center"
                >
                  {card.parent.title}
                </ItemLink>
              )}
            </>
          ) : (
            'No parent'
          )}
        </span>
      ) : null}
      <span className="flex items-start gap-1.5 text-[length:var(--text-sm)] text-ink">
        <TypeIcon type="task" />
        <span data-testid={id(ids.cardTitle)} className="[overflow-wrap:anywhere]">
          {preview ? (
            card.title
          ) : (
            <ItemLink
              itemKey={card.key}
              className="text-inherit no-underline hover:underline touch:flex touch:min-h-[var(--touch-target)] touch:items-center"
            >
              {card.title}
            </ItemLink>
          )}
        </span>
      </span>
      <span className="flex flex-wrap items-center gap-1.5 text-[length:var(--text-xs)] text-ink-muted">
        {fields.showKey ? (
          <span data-testid={id(ids.cardKey)} className="whitespace-nowrap">
            {card.key}
          </span>
        ) : null}
        {fields.showTags
          ? card.tags.map((tag) => (
              <span key={tag.name} data-testid={id(ids.cardTag)} data-tone={tag.colour ?? 'muted'}>
                <Chip tone={tag.colour ?? 'muted'}>{tag.name}</Chip>
              </span>
            ))
          : null}
        <span className="flex-1" />
        {fields.showPoints && card.tokens != null ? (
          // The card's own ink: the footer around it is muted.
          <span data-testid={id(ids.cardPoints)} className="inline-flex text-ink">
            <EstimateMark tokens={card.tokens} type={card.type.id} />
          </span>
        ) : fields.showPoints && (card.points !== null || fields.showEmptyFields) ? (
          <span data-testid={id(ids.cardPoints)}>{card.points ?? '–'}</span>
        ) : null}
        {pickUp ? (
          <button
            type="button"
            data-testid={id(ids.cardPickUp)}
            className="hidden h-5 items-center rounded-full border border-signal bg-panel px-[7px] text-[length:var(--text-2xs)] font-semibold whitespace-nowrap text-signal group-focus-within:inline-flex group-hover:inline-flex touch:inline-flex touch:h-8 touch:min-w-8 touch:justify-center touch:border-transparent touch:bg-transparent touch:px-0"
            onClick={pickUp}
          >
            <span className="touch:inline-flex touch:h-7 touch:items-center touch:rounded-full touch:border touch:border-signal touch:bg-panel touch:px-2.5">
              Pick up
            </span>
          </button>
        ) : null}
        {fields.showAssignee ? (
          <span data-testid={id(ids.cardAssignee)} className={pickUp ? 'touch:hidden' : undefined}>
            <Avatar {...(card.assignee ?? {})} />
          </span>
        ) : null}
        {actions}
      </span>
      <CardExtraFields fields={card.extraFields} />
    </article>
  );
}

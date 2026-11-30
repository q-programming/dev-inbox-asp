import { AdoLinkedWorkItem, InboxItemDetail } from '@api';
import Box from '@mui/material/Box';
import Chip from '@mui/material/Chip';

import ItemTypeIcon from '@shared/components/itemTypeIcon/ItemTypeIcon';
import Link from '@mui/material/Link';
import Paper from '@mui/material/Paper';
import Stack from '@mui/material/Stack';
import Typography from '@mui/material/Typography';
import { formatRelativeTime } from '@utils/date';
import {
  ADO_STATE_CHIP_COLOR,
  REASON_CHIP_COLOR,
  translateInboxReason,
} from '@feature/inbox/utils/reason';
import InboxDetailHeader from '../InboxDetailHeader';
import InboxDetailFooter from '../InboxDetailFooter';
import PersonAvatar from '../shared/PersonAvatar';
import CommentCard from '../shared/CommentCard';
import RichContent from '../shared/RichContent';
import CollapsibleSection from '../shared/CollapsibleSection';

interface IAdoDetail {
  details: InboxItemDetail;
}

const LINK_RELATION_LABEL: Record<string, string> = {
  parent: 'Parent',
  child: 'Child',
  related: 'Related',
  other: 'Other',
};

const LINK_RELATION_ORDER = ['parent', 'child', 'related', 'other'];

/** Groups linked work items by relation in ADO's display order (Parent, Child, Related). */
const groupByRelation = (items: AdoLinkedWorkItem[]): [string, AdoLinkedWorkItem[]][] =>
  LINK_RELATION_ORDER.map((relation): [string, AdoLinkedWorkItem[]] => [
    relation,
    items.filter((item) => item.relation === relation),
  ]).filter(([, group]) => group.length > 0);

/** Theme palette path for the small state dot, derived from the same mapping as the state chip. */
const stateDotColor = (state: string): string => {
  const color = ADO_STATE_CHIP_COLOR[state.toLowerCase()];
  return color && color !== 'default' ? `${color}.main` : 'text.disabled';
};

const AdoDetail = ({ details }: IAdoDetail) => {
  const workItem = details.ado ?? {};

  return (
    <Box
      data-testid="ado-detail"
      sx={{
        display: 'flex',
        flexDirection: 'column',
        height: '100%',
        minHeight: 0,
      }}
    >
      <InboxDetailHeader
        details={details}
        url={workItem?.url}
        identifier={workItem.workItemId}
        origin={workItem.organization}
      />

      <Box
        sx={{
          flex: 1,
          overflow: 'auto',
          px: { xs: 2, md: 3 },
          py: 2,
          display: 'flex',
          flexDirection: 'column',
          gap: 2,
          minWidth: 0,
        }}
      >
        <Stack
          direction="row"
          spacing={1}
          sx={{ alignItems: 'center', flexWrap: 'wrap', rowGap: 0.5 }}
        >
          {!!details.reason && (
            <Chip
              data-testid="ado-detail-reason-chip"
              data-reason={details.reason}
              size="small"
              color={REASON_CHIP_COLOR[details.reason] ?? 'default'}
              label={translateInboxReason(details.reason)}
            />
          )}
        </Stack>

        <Paper variant="outlined" sx={{ padding: 2, minWidth: 0 }}>
          <Stack
            direction="row"
            spacing={1}
            sx={{ justifyContent: 'space-between', alignItems: 'flex-start' }}
          >
            <Stack direction="row" spacing={1.5} sx={{ alignItems: 'center', minWidth: 0 }}>
              <PersonAvatar person={workItem.assignedTo} />
              <Box sx={{ minWidth: 0 }}>
                <Typography variant="body2" noWrap sx={{ fontWeight: 600 }}>
                  assigned to{' '}
                  <Box component="span" data-testid="ado-detail-assignee-name">
                    {workItem.assignedTo?.displayName ?? workItem.assignedTo?.login ?? 'unassigned'}
                  </Box>
                </Typography>
                <Typography variant="caption" color="text.secondary">
                  {formatRelativeTime(workItem.createdAt)}
                </Typography>
              </Box>
            </Stack>

            <Box sx={{ textAlign: 'right', flexShrink: 0 }}>
              <Typography
                data-testid="ado-detail-unread-indicator"
                data-unread={!details.isDone}
                variant="caption"
                sx={{ color: !details.isDone ? 'primary.main' : 'text.secondary' }}
              >
                <Box component="span" sx={{ fontWeight: 600 }}>
                  <Chip
                    data-testid="ado-detail-status"
                    label={workItem.state ?? '—'}
                    color={ADO_STATE_CHIP_COLOR[workItem.state?.toLowerCase() ?? ''] ?? 'default'}
                    size="small"
                    sx={{ fontWeight: 600, height: 20, minWidth: 0, marginRight: 0.5 }}
                  />
                </Box>
                {formatRelativeTime(workItem.updatedAt)}
              </Typography>
            </Box>
          </Stack>

          <Box
            sx={{
              display: 'grid',
              gridTemplateColumns: { xs: 'minmax(0, 1fr)', md: 'minmax(0, 2fr) minmax(0, 1fr)' },
              columnGap: 4,
              alignItems: 'start',
            }}
          >
            <Box sx={{ minWidth: 0 }} data-testid="ado-detail-main">
              {!!workItem.area && (
                <Box sx={{ mt: 2.5, minWidth: 0 }} data-testid="ado-detail-area-section">
                  <Typography variant="overline" color="text.secondary">
                    Area Path
                  </Typography>
                  <Box data-testid="ado-detail-area" sx={{ mt: 0.5, minWidth: 0 }}>
                    <Typography variant="body2" noWrap component="span" sx={{ display: 'block' }}>
                      {workItem.area.split('\\')[0]}
                    </Typography>
                    {workItem.area.includes('\\') && (
                      <Typography
                        variant="caption"
                        color="text.secondary"
                        noWrap
                        component="span"
                        sx={{ display: 'block' }}
                      >
                        {workItem.area.split('\\').slice(1).join(' \\ ')}
                      </Typography>
                    )}
                  </Box>
                </Box>
              )}

              {!!workItem.tags?.length && (
                <Box sx={{ mt: 2.5 }} data-testid="ado-detail-tags">
                  <Typography variant="overline" color="text.secondary">
                    Labels
                  </Typography>
                  <Stack
                    direction="row"
                    spacing={0.75}
                    sx={{ mt: 0.5, flexWrap: 'wrap', rowGap: 0.75 }}
                  >
                    {workItem.tags.map((tag) => (
                      <Chip key={tag} size="small" label={tag} />
                    ))}
                  </Stack>
                </Box>
              )}

              {!!workItem.description && (
                <CollapsibleSection title="Description" data-testid="ado-detail-description">
                  <RichContent format={workItem.descriptionFormat}>
                    {workItem.description}
                  </RichContent>
                </CollapsibleSection>
              )}

              {!!workItem.acceptanceCriteria && (
                <CollapsibleSection
                  title="Acceptance Criteria"
                  data-testid="ado-detail-acceptance-criteria"
                >
                  <RichContent format={workItem.acceptanceCriteriaFormat}>
                    {workItem.acceptanceCriteria}
                  </RichContent>
                </CollapsibleSection>
              )}

              {!!workItem.reproSteps && (
                <CollapsibleSection title="Repro Steps" data-testid="ado-detail-repro-steps">
                  <RichContent format={workItem.reproStepsFormat}>
                    {workItem.reproSteps}
                  </RichContent>
                </CollapsibleSection>
              )}
            </Box>

            {!!workItem.linkedWorkItems?.length && (
              <Box
                data-testid="ado-detail-side"
                sx={{
                  display: 'flex',
                  flexDirection: 'column',
                  gap: 2,
                  minWidth: 0,
                  mt: 2.5,
                }}
              >
                {!!workItem.linkedWorkItems?.length && (
                  <CollapsibleSection
                    title="Related Work"
                    noTopMargin
                    data-testid="ado-detail-linked-items"
                  >
                    <Stack spacing={1.5}>
                      {groupByRelation(workItem.linkedWorkItems).map(([relation, items]) => (
                        <Box key={relation} sx={{ minWidth: 0 }}>
                          <Typography
                            variant="caption"
                            color="text.secondary"
                            sx={{ fontWeight: 600 }}
                          >
                            {LINK_RELATION_LABEL[relation] ?? relation}
                          </Typography>
                          <Stack spacing={1} sx={{ mt: 0.5 }}>
                            {items.map((linked) => (
                              <Stack
                                key={`${relation}-${linked.id}`}
                                data-testid="ado-detail-linked-item"
                                direction="row"
                                spacing={1}
                                sx={{ alignItems: 'center', minWidth: 0 }}
                              >
                                <ItemTypeIcon itemType={linked.itemType} size={16} />
                                <Box sx={{ minWidth: 0, flex: 1 }}>
                                  <Link
                                    href={linked.url}
                                    target="_blank"
                                    rel="noopener noreferrer"
                                    underline="hover"
                                    variant="body2"
                                    noWrap
                                    sx={{ display: 'block', fontWeight: 600 }}
                                  >
                                    #{linked.id} {linked.title}
                                  </Link>
                                  {!!linked.state && (
                                    <Stack
                                      direction="row"
                                      spacing={0.75}
                                      sx={{ alignItems: 'center' }}
                                    >
                                      <Box
                                        data-testid="ado-detail-linked-item-state-dot"
                                        sx={{
                                          width: 8,
                                          height: 8,
                                          flexShrink: 0,
                                          borderRadius: '50%',
                                          bgcolor: stateDotColor(linked.state),
                                        }}
                                      />
                                      <Typography variant="caption" color="text.secondary">
                                        {linked.state}
                                      </Typography>
                                    </Stack>
                                  )}
                                </Box>
                              </Stack>
                            ))}
                          </Stack>
                        </Box>
                      ))}
                    </Stack>
                  </CollapsibleSection>
                )}
              </Box>
            )}
          </Box>
        </Paper>
        {!!workItem.comments?.length && (
          <Box sx={{ minWidth: 0 }} data-testid="ado-detail-comments">
            <Typography variant="subtitle2" sx={{ mb: 1 }}>
              Latest comments
            </Typography>
            {workItem.comments.map((comment, index) => (
              <CommentCard
                key={`${comment.author?.login ?? comment.author?.displayName ?? 'anon'}-${comment.createdAt}-${index}`}
                author={comment.author}
                body={comment.body}
                createdAt={comment.createdAt}
                format={comment.bodyFormat}
                authorTestId="ado-detail-comment-author"
                bodyTestId="ado-detail-comment-body"
              />
            ))}
          </Box>
        )}
      </Box>
      <InboxDetailFooter details={details} />
    </Box>
  );
};

export default AdoDetail;

import { SyncStatus, type InboxStatus } from '@api';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect } from 'react';
import { useInboxStore } from '../store/inbox.store';
import { authKeys } from '@shared/hooks/useAuthQuery.ts';
import { inboxApi, inboxKeys } from './useInboxQuery';
import { ApiError } from '@shared/api/httpClient';
import useAlertStore, { AlertType } from '@shared/store/alert.store';

export const heartbeatKeys = {
  all: ['heartbeat'] as const,
  status: ['heartbeat', 'status'] as const,
} as const;

export const useInboxHeartbeat = () => {
  const queryClient = useQueryClient();
  const setStatus = useInboxStore((state) => state.setStatus);
  const status = useInboxStore((state) => state.status);
  const addAlert = useAlertStore((state) => state.addAlert);

  const query = useQuery<InboxStatus, ApiError>({
    queryKey: heartbeatKeys.status,
    queryFn: () => inboxApi.getInboxStatus(),
    refetchInterval: SyncStatus.Running == status?.syncStatus ? 5000 : 30000,
  });

  useEffect(() => {
    if (!query.data) {
      return;
    }

    const previousStatus = useInboxStore.getState().status;
    const previousVersion = previousStatus?.version;

    const nextVersion = query.data.version;

    setStatus(query.data);

    // Only a *transition* into "failed" is news — a status inherited from an earlier run (first
    // load, or reconnecting an integration before the next sync reports back) must not alert.
    if (
      previousStatus &&
      previousStatus.syncStatus !== SyncStatus.Failed &&
      query.data.syncStatus === SyncStatus.Failed
    ) {
      addAlert({
        type: AlertType.WARNING,
        message: 'Sync incomplete — an integration failed. Check Settings → Integrations.',
      });
    }

    const hasKnownPreviousVersion = previousVersion !== undefined && previousVersion !== null;

    const hasKnownNextVersion = nextVersion !== undefined && nextVersion !== null;

    const versionChanged =
      hasKnownPreviousVersion && hasKnownNextVersion && previousVersion !== nextVersion;

    if (versionChanged) {
      // a finished sync also rewrites each integration's last-sync result, which lives on /me
      queryClient.invalidateQueries({ queryKey: authKeys.me });
      queryClient.invalidateQueries({
        queryKey: inboxKeys.items,
      });
      queryClient.invalidateQueries({
        queryKey: inboxKeys.summary,
      });
    }
  }, [query.data, queryClient, setStatus, addAlert]);

  return query;
};

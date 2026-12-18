import { useCallback, useEffect, useState } from 'react';
import { AlertTriangle, RefreshCw, ServerCrash } from 'lucide-react';
import { systemApi } from '../api/endpoints';
import type { SystemStatus } from '../api/types';

export type ServiceState = { status: SystemStatus | null; unreachable: boolean; checking: boolean; retry: () => void };

/** Polls /api/v1/system/status so the UI can explain missing data instead of showing empty sections. */
export function useServiceStatus(): ServiceState {
  const [status, setStatus] = useState<SystemStatus | null>(null);
  const [unreachable, setUnreachable] = useState(false);
  const [checking, setChecking] = useState(true);

  const retry = useCallback(() => {
    setChecking(true);
    systemApi.status()
      .then(s => { setStatus(s); setUnreachable(false); })
      .catch(() => { setStatus(null); setUnreachable(true); })
      .finally(() => setChecking(false));
  }, []);

  useEffect(() => { retry(); }, [retry]);
  return { status, unreachable, checking, retry };
}

/** Banner shown when the API is down, the database is unreachable or reference data is missing. */
export function ServiceBanner({ state, onRetry }: { state: ServiceState; onRetry: () => void }) {
  const { status, unreachable, checking } = state;
  if (checking && !status && !unreachable) return null;
  if (!unreachable && (!status || status.issues.length === 0)) return null;

  const down = unreachable || status?.status === 'unavailable';
  return (
    <div className={`service-banner ${down ? 'down' : 'warn'}`} role="alert">
      <div className="wrap service-banner-inner">
        {down ? <ServerCrash size={20} /> : <AlertTriangle size={20} />}
        <div>
          <b>{unreachable ? 'Live rates and products are unavailable right now.' : down ? 'Our services are temporarily unavailable.' : 'Some information may be out of date.'}</b>
          <p>{unreachable ? 'We could not reach the loan service. Please try again in a moment.' : status!.issues[0]}</p>
          {import.meta.env.DEV && unreachable && (
            <p className="service-dev">
              Developer hint: the API is not responding on <code>/api</code>. Start it with <code>dotnet run --project .\src\LoanPortal.API --launch-profile http</code>.
              If it stops immediately, run <code>setup-dev-secrets.ps1</code> (missing <code>Jwt:SecretKey</code> / <code>DocumentStorage:EncryptionKey</code>) and check SQL Server is running.
            </p>
          )}
        </div>
        <button className="btn btn-sm btn-outline" onClick={onRetry} disabled={checking}><RefreshCw size={14} className={checking ? 'spin' : ''} /> Retry</button>
      </div>
    </div>
  );
}

/** Inline error state for a section that failed to load. */
export function LoadError({ title, text, onRetry }: { title: string; text?: string; onRetry?: () => void }) {
  return (
    <div className="load-error">
      <ServerCrash size={22} />
      <div><b>{title}</b>{text && <p>{text}</p>}</div>
      {onRetry && <button className="btn btn-outline btn-sm" onClick={onRetry}><RefreshCw size={14} /> Try again</button>}
    </div>
  );
}

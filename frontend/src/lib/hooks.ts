import { useCallback, useEffect, useRef, useState } from 'react';
import { ApiError } from '../api/client';

/** Loads data on mount / when deps change, exposing loading, error and reload. */
export function useAsync<T>(loader: () => Promise<T>, deps: unknown[] = []) {
  const [data, setData] = useState<T | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);
  const loaderRef = useRef(loader);
  loaderRef.current = loader;

  const reload = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      setData(await loaderRef.current());
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Something went wrong.');
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void reload();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, deps);

  return { data, setData, error, loading, reload };
}

/** Field-level + general error state for forms backed by RFC 7807 validation errors. */
export function useFormErrors() {
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});
  const [formError, setFormError] = useState<string | null>(null);

  const capture = (e: unknown) => {
    if (e instanceof ApiError) {
      const mapped: Record<string, string> = {};
      Object.entries(e.fieldErrors).forEach(([k, v]) => (mapped[k.toLowerCase()] = v[0]));
      setFieldErrors(mapped);
      setFormError(Object.keys(mapped).length ? null : e.message);
    } else {
      setFormError(e instanceof Error ? e.message : 'Something went wrong.');
    }
  };

  const clear = () => {
    setFieldErrors({});
    setFormError(null);
  };

  return { fieldErrors, formError, setFormError, setFieldErrors, capture, clear, err: (k: string) => fieldErrors[k.toLowerCase()] };
}

export function useDebounced<T>(value: T, delay = 350) {
  const [v, setV] = useState(value);
  useEffect(() => {
    const t = setTimeout(() => setV(value), delay);
    return () => clearTimeout(t);
  }, [value, delay]);
  return v;
}

import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { refreshSession, session } from '../api/client';
import { authApi } from '../api/endpoints';
import type { AuthResponse, Role, UserProfile } from '../api/types';

interface AuthState {
  user: UserProfile | null;
  ready: boolean;
  login: (email: string, password: string) => Promise<UserProfile>;
  logout: () => Promise<void>;
  updateUser: (u: UserProfile) => void;
}

const AuthContext = createContext<AuthState | null>(null);

export const homeFor = (role: Role) =>
  role === 'Customer' ? '/app/dashboard' : role === 'LoanOfficer' ? '/app/reviews' : '/app/admin';

/**
 * The access token lives only in memory. On page load we try a silent refresh using the
 * HttpOnly cookie, so a reload keeps the user signed in without exposing tokens to JavaScript storage.
 */
export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<UserProfile | null>(null);
  const [ready, setReady] = useState(false);

  useEffect(() => {
    session.onRefreshed(body => setUser((body as AuthResponse).user));
    session.onLost(() => {
      session.setToken(null);
      setUser(null);
    });
    void refreshSession().finally(() => setReady(true));
  }, []);

  const login = useCallback(async (email: string, password: string) => {
    const res = await authApi.login(email, password);
    session.setToken(res.accessToken);
    setUser(res.user);
    return res.user;
  }, []);

  const logout = useCallback(async () => {
    try {
      await authApi.logout();
    } finally {
      session.setToken(null);
      setUser(null);
    }
  }, []);

  const value = useMemo(() => ({ user, ready, login, logout, updateUser: setUser }), [user, ready, login, logout]);
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider');
  return ctx;
}

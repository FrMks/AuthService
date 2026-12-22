"use client";

import {
  getAccessSession,
  restoreAccessSession,
  subscribeToAccessSession,
} from "@/shared/api/apiClient";
import { useRouter } from "next/navigation";
import { useEffect, useState, useSyncExternalStore, type ReactNode } from "react";

type RoleGateProps = {
  allowedRoles: readonly string[];
  children: ReactNode;
};

function getServerSession() {
  return null;
}

export function RoleGate({ allowedRoles, children }: RoleGateProps) {
  const router = useRouter();
  const session = useSyncExternalStore(subscribeToAccessSession, getAccessSession, getServerSession);
  const [restorationFinished, setRestorationFinished] = useState(false);

  useEffect(() => {
    let active = true;

    async function restore() {
      try {
        await restoreAccessSession();
      } catch {
        // Клиент API завершает сессию, если refresh отклонён.
      } finally {
        if (active) {
          setRestorationFinished(true);
        }
      }
    }

    void restore();
    return () => {
      active = false;
    };
  }, []);

  useEffect(() => {
    if (restorationFinished && session === null) {
      router.replace("/login");
    }
  }, [restorationFinished, router, session]);

  if (!restorationFinished) {
    return <p role="status">Восстанавливаем сессию…</p>;
  }

  if (session === null) {
    return null;
  }

  if (!allowedRoles.some((role) => session.user.roles.includes(role))) {
    return (
      <section aria-labelledby="access-denied-title">
        <h1 id="access-denied-title">403 — Доступ запрещён</h1>
        <p>У твоего аккаунта нет роли для доступа к этой странице.</p>
      </section>
    );
  }

  return children;
}

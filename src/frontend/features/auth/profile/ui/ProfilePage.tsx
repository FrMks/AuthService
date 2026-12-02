"use client";

import { getCurrentUser } from "@/entities/auth/api/getCurrentUser";
import { removeAuthToken } from "@/entities/auth/lib/tokenStorage";
import type { CurrentUser } from "@/entities/auth/model/types";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";

export function ProfilePage() {
    const router = useRouter();

    const [user, setUser] = useState<CurrentUser | null>(null);
    const [isLoading, setIsLoading] = useState(true);

    useEffect(() => {
        async function loadUser() {
            try {
                const currentUser = await getCurrentUser();

                setUser(currentUser);
            } catch {
                removeAuthToken();
                router.push("/register");
            } finally {
                setIsLoading(false);
            }
        }

        loadUser();
    }, [router]);

    if (isLoading) {
        return <p>Loading...</p>;
    }

    if (user === null) {
        return null;
    }

    function handleLogout() {
        removeAuthToken();
        router.push("/register");
    }

    return (
        <main>
            <h1>Profile</h1>

            <p>
                <strong>ID:</strong> {user.id}
            </p>

            <p>
                <strong>Email:</strong> {user.email}
            </p>

            <button type="button" onClick={handleLogout}>
                Logout
            </button>
        </main>
    );
}

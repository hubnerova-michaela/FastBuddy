-- Úpravy jen konkrétních sloupců.
--
-- RLS hlídá, KTERÉ řádky smí uživatel měnit, ne KTERÉ sloupce. Příjemce povzbuzení by jinak
-- mohl v přijatém řádku přepsat odesílatele nebo emoji a u profilu i jiné sloupce než jméno.
-- Aplikace mění jen jméno (profiles) a „přečteno“ (cheers), takže nic jiného nepovolíme.

revoke update on public.profiles from authenticated;
grant update (display_name, updated_at) on public.profiles to authenticated;

revoke update on public.cheers from authenticated;
grant update (seen_at) on public.cheers to authenticated;

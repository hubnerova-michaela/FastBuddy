-- FastBuddy: základní schéma pro synchronizaci, přátele a reakce.
--
-- Zásady:
--  * Každá tabulka má RLS; přístup z aplikace je povolený výslovně (GRANT) jen roli
--    "authenticated" – nové tabulky se v projektu automaticky nevystavují.
--  * Půsty (fasts) vidí jen vlastník. Přátelé vidí jen veřejný stav (statuses),
--    takže se k nim nikdy nedostanou poznámky ani historie.
--  * Párování přátel jen přes RPC funkce s kódem pozvánky.

-- ---------------------------------------------------------------------------
-- Profily
-- ---------------------------------------------------------------------------
create table public.profiles (
    id           uuid primary key references auth.users (id) on delete cascade,
    display_name text not null default '' check (char_length(display_name) <= 40),
    created_at   timestamptz not null default now(),
    updated_at   timestamptz not null default now()
);

create or replace function public.handle_new_user()
returns trigger
language plpgsql
security definer
set search_path = ''
as $$
begin
    insert into public.profiles (id, display_name)
    values (new.id, coalesce(split_part(new.email, '@', 1), ''));
    return new;
end;
$$;

create trigger on_auth_user_created
    after insert on auth.users
    for each row execute function public.handle_new_user();

-- ---------------------------------------------------------------------------
-- Přátelé (symetricky: dvojice řádků A→B a B→A)
-- ---------------------------------------------------------------------------
create table public.friendships (
    user_id    uuid not null references auth.users (id) on delete cascade,
    friend_id  uuid not null references auth.users (id) on delete cascade,
    created_at timestamptz not null default now(),
    primary key (user_id, friend_id),
    check (user_id <> friend_id)
);

-- Pomocná funkce pro RLS (security definer – nečte přes RLS, nehrozí rekurze).
create or replace function public.is_friend(other uuid)
returns boolean
language sql
stable
security definer
set search_path = ''
as $$
    select exists (
        select 1 from public.friendships f
        where f.user_id = (select auth.uid()) and f.friend_id = other
    );
$$;

-- ---------------------------------------------------------------------------
-- Půsty (kopie lokální SQLite, offline-first)
-- ---------------------------------------------------------------------------
create table public.fasts (
    id                uuid primary key,
    owner_id          uuid not null default auth.uid() references auth.users (id) on delete cascade,
    plan_type         smallint not null,
    target_minutes    integer not null check (target_minutes between 60 and 10080),
    started_at        timestamptz not null,
    ended_at          timestamptz,
    note              text check (char_length(note) <= 2000),
    created_at        timestamptz not null,
    updated_at        timestamptz not null,                 -- čas změny na klientovi (last-write-wins)
    is_deleted        boolean not null default false,       -- tombstone
    server_updated_at timestamptz not null default now()    -- čas zápisu na serveru (checkpoint pro stahování)
);

create index fasts_owner_server_updated_idx on public.fasts (owner_id, server_updated_at);

-- Last-write-wins i na serveru: starší verze (podle updated_at) nepřepíše novější.
create or replace function public.fasts_before_write()
returns trigger
language plpgsql
set search_path = ''
as $$
begin
    if tg_op = 'UPDATE' then
        if new.updated_at < old.updated_at then
            return old; -- ponecháme novější verzi
        end if;
        new.owner_id := old.owner_id; -- vlastníka nejde změnit
    end if;
    new.server_updated_at := now();
    return new;
end;
$$;

create trigger fasts_before_write
    before insert or update on public.fasts
    for each row execute function public.fasts_before_write();

-- ---------------------------------------------------------------------------
-- Veřejný stav pro přátele (jeden řádek na uživatele, zapisuje ho klient)
-- ---------------------------------------------------------------------------
create table public.statuses (
    user_id         uuid primary key default auth.uid() references auth.users (id) on delete cascade,
    is_fasting      boolean not null default false,
    fast_started_at timestamptz,
    target_minutes  integer,
    current_streak  integer not null default 0,
    updated_at      timestamptz not null default now()
);

-- ---------------------------------------------------------------------------
-- Kódy pozvánek
-- ---------------------------------------------------------------------------
create table public.invite_codes (
    code       text primary key,
    owner_id   uuid not null default auth.uid() references auth.users (id) on delete cascade,
    created_at timestamptz not null default now(),
    expires_at timestamptz not null default now() + interval '7 days'
);

create or replace function public.create_invite_code()
returns text
language plpgsql
security definer
set search_path = ''
as $$
declare
    alphabet constant text := 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789'; -- bez 0/O, 1/I
    me uuid := auth.uid();
    new_code text;
begin
    if me is null then
        raise exception 'not_authenticated';
    end if;

    delete from public.invite_codes where owner_id = me or expires_at < now();

    loop
        new_code := '';
        for i in 1..6 loop
            new_code := new_code || substr(alphabet, 1 + floor(random() * length(alphabet))::int, 1);
        end loop;
        begin
            insert into public.invite_codes (code, owner_id) values (new_code, me);
            return new_code;
        exception when unique_violation then
            -- vzácná kolize, zkusíme jiný kód
        end;
    end loop;
end;
$$;

create or replace function public.accept_invite_code(p_code text)
returns uuid
language plpgsql
security definer
set search_path = ''
as $$
declare
    me uuid := auth.uid();
    inviter uuid;
begin
    if me is null then
        raise exception 'not_authenticated';
    end if;

    select owner_id into inviter
    from public.invite_codes
    where code = upper(trim(p_code)) and expires_at > now();

    if inviter is null then
        raise exception 'invalid_code';
    end if;
    if inviter = me then
        raise exception 'own_code';
    end if;

    insert into public.friendships (user_id, friend_id) values (me, inviter), (inviter, me)
    on conflict do nothing;

    delete from public.invite_codes where code = upper(trim(p_code)); -- jednorázový
    return inviter;
end;
$$;

create or replace function public.remove_friend(p_friend uuid)
returns void
language sql
security definer
set search_path = ''
as $$
    delete from public.friendships
    where (user_id = (select auth.uid()) and friend_id = p_friend)
       or (user_id = p_friend and friend_id = (select auth.uid()));
$$;

-- ---------------------------------------------------------------------------
-- Povzbuzující reakce
-- ---------------------------------------------------------------------------
create table public.cheers (
    id         uuid primary key default gen_random_uuid(),
    from_user  uuid not null default auth.uid() references auth.users (id) on delete cascade,
    to_user    uuid not null references auth.users (id) on delete cascade,
    emoji      text not null check (char_length(emoji) between 1 and 16),
    message    text check (char_length(message) <= 200),
    created_at timestamptz not null default now(),
    seen_at    timestamptz
);

create index cheers_to_user_created_idx on public.cheers (to_user, created_at desc);

-- ---------------------------------------------------------------------------
-- Row Level Security
-- ---------------------------------------------------------------------------
alter table public.profiles     enable row level security;
alter table public.friendships  enable row level security;
alter table public.fasts        enable row level security;
alter table public.statuses     enable row level security;
alter table public.invite_codes enable row level security;
alter table public.cheers       enable row level security;

-- profiles: svůj a přátel číst, svůj upravovat
create policy "profiles: read own and friends" on public.profiles
    for select to authenticated
    using (id = (select auth.uid()) or public.is_friend(id));
create policy "profiles: update own" on public.profiles
    for update to authenticated
    using (id = (select auth.uid())) with check (id = (select auth.uid()));

-- friendships: jen vlastní řádky (zakládání/rušení přes RPC)
create policy "friendships: read own" on public.friendships
    for select to authenticated
    using (user_id = (select auth.uid()));

-- fasts: jen vlastník
create policy "fasts: owner all" on public.fasts
    for all to authenticated
    using (owner_id = (select auth.uid())) with check (owner_id = (select auth.uid()));

-- statuses: číst svůj a přátel, zapisovat svůj
create policy "statuses: read own and friends" on public.statuses
    for select to authenticated
    using (user_id = (select auth.uid()) or public.is_friend(user_id));
create policy "statuses: insert own" on public.statuses
    for insert to authenticated
    with check (user_id = (select auth.uid()));
create policy "statuses: update own" on public.statuses
    for update to authenticated
    using (user_id = (select auth.uid())) with check (user_id = (select auth.uid()));

-- invite_codes: vidím jen svoje (vytváření přes RPC)
create policy "invite_codes: read own" on public.invite_codes
    for select to authenticated
    using (owner_id = (select auth.uid()));

-- cheers: posílat jen přátelům, číst odeslané a přijaté, přijaté označit jako přečtené
create policy "cheers: send to friends" on public.cheers
    for insert to authenticated
    with check (from_user = (select auth.uid()) and public.is_friend(to_user));
create policy "cheers: read sent and received" on public.cheers
    for select to authenticated
    using (from_user = (select auth.uid()) or to_user = (select auth.uid()));
create policy "cheers: mark received as seen" on public.cheers
    for update to authenticated
    using (to_user = (select auth.uid())) with check (to_user = (select auth.uid()));

-- ---------------------------------------------------------------------------
-- Oprávnění pro Data API (automatické vystavení tabulek je v projektu vypnuté)
-- ---------------------------------------------------------------------------
revoke all on public.profiles, public.friendships, public.fasts, public.statuses,
              public.invite_codes, public.cheers from anon;

grant select, update                 on public.profiles     to authenticated;
grant select                         on public.friendships  to authenticated;
grant select, insert, update, delete on public.fasts        to authenticated;
grant select, insert, update         on public.statuses     to authenticated;
grant select                         on public.invite_codes to authenticated;
grant select, insert, update         on public.cheers       to authenticated;

revoke execute on function public.create_invite_code()      from public, anon;
revoke execute on function public.accept_invite_code(text)  from public, anon;
revoke execute on function public.remove_friend(uuid)       from public, anon;
revoke execute on function public.is_friend(uuid)           from public, anon;
revoke execute on function public.handle_new_user()         from public, anon, authenticated;
grant  execute on function public.create_invite_code()      to authenticated;
grant  execute on function public.accept_invite_code(text)  to authenticated;
grant  execute on function public.remove_friend(uuid)       to authenticated;
grant  execute on function public.is_friend(uuid)           to authenticated;

-- ---------------------------------------------------------------------------
-- Realtime: živý stav přátel a nové reakce (doručuje se podle RLS)
-- ---------------------------------------------------------------------------
alter publication supabase_realtime add table public.statuses, public.cheers;

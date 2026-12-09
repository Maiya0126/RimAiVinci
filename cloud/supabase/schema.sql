-- RimAiVinci cloud portrait library schema.
-- Run this in the Supabase SQL Editor of the project used by the mod.
--
-- Design notes:
--   * All writes go through Edge Functions using the service role key.
--   * RLS is enabled and no public policy is created, so anon/authenticated
--     keys cannot read or write these tables directly.
--   * SteamID64 is stored in plain text only in whitelist/banned_users for
--     moderation. Public content uses author_steam_hash (HMAC-SHA256).

create table if not exists public.portraits (
  id uuid primary key,
  title text not null default '',
  author text not null default '',
  author_steam_hash text not null,
  prompt text not null,
  negative text not null default '',
  provider text not null default '',
  model text not null default '',
  style text not null default '',
  mode smallint not null default 0,
  i2i_strength real,
  pawn_type smallint not null default 0,
  race text not null default '',
  gender text not null default '',
  state smallint not null default 0,
  tags text not null default '',
  is_original boolean not null default true,
  note text not null default '',
  thumb_path text not null,
  preview_path text not null,
  prompt_hash text not null default '',
  is_active boolean not null default true,
  report_count integer not null default 0,
  stat_likes integer not null default 0,
  stat_downloads integer not null default 0,
  stat_uses integer not null default 0,
  files_removed boolean not null default false,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);

create index if not exists portraits_active_created_idx
  on public.portraits (is_active, created_at desc);
create index if not exists portraits_author_hash_idx
  on public.portraits (author_steam_hash);
create unique index if not exists portraits_author_prompt_uniq
  on public.portraits (author_steam_hash, prompt_hash)
  where prompt_hash <> '';

create table if not exists public.portrait_interactions (
  portrait_id uuid not null references public.portraits(id) on delete cascade,
  steam_hash text not null,
  vote smallint not null default 0,
  downloaded boolean not null default false,
  applied boolean not null default false,
  updated_at timestamptz not null default now(),
  primary key (portrait_id, steam_hash)
);

create table if not exists public.portrait_reports (
  id bigserial primary key,
  portrait_id uuid not null references public.portraits(id) on delete cascade,
  reporter_hash text not null,
  reason text not null default '',
  note text not null default '',
  created_at timestamptz not null default now(),
  unique (portrait_id, reporter_hash)
);

create table if not exists public.banned_users (
  steam_id64 text primary key,
  reason text not null default '',
  created_at timestamptz not null default now()
);

create table if not exists public.whitelist (
  steam_id64 text primary key,
  note text not null default '',
  created_at timestamptz not null default now()
);

-- Recalculate the three public counters for one portrait.
create or replace function public.rav_refresh_portrait_stats(p_id uuid)
returns void
language plpgsql
security definer
set search_path = public
as $$
begin
  update public.portraits p
  set stat_likes = coalesce((
        select count(*) from public.portrait_interactions i
        where i.portrait_id = p_id and i.vote = 1), 0),
      stat_downloads = coalesce((
        select count(*) from public.portrait_interactions i
        where i.portrait_id = p_id and i.downloaded), 0),
      stat_uses = coalesce((
        select count(*) from public.portrait_interactions i
        where i.portrait_id = p_id and i.applied), 0)
  where p.id = p_id;
end;
$$;

-- Count reports, hide at 3 valid reports.
create or replace function public.rav_report_after_insert()
returns trigger
language plpgsql
security definer
set search_path = public
as $$
begin
  update public.portraits
  set report_count = report_count + 1,
      is_active = case when report_count + 1 >= 3 then false else is_active end,
      updated_at = case when report_count + 1 >= 3 then now() else updated_at end
  where id = new.portrait_id;
  return new;
end;
$$;

drop trigger if exists rav_report_after_insert on public.portrait_reports;
create trigger rav_report_after_insert
after insert on public.portrait_reports
for each row execute function public.rav_report_after_insert();

-- Record one interaction atomically, then refresh counters.
create or replace function public.rav_record_interaction(
  p_id uuid,
  p_hash text,
  p_action text
)
returns boolean
language plpgsql
security definer
set search_path = public
as $$
begin
  if not exists (
    select 1 from public.portraits where id = p_id and is_active
  ) then
    return false;
  end if;

  insert into public.portrait_interactions (portrait_id, steam_hash)
  values (p_id, p_hash)
  on conflict (portrait_id, steam_hash) do nothing;

  if p_action = 'like' then
    update public.portrait_interactions
    set vote = 1, updated_at = now()
    where portrait_id = p_id and steam_hash = p_hash;
  elsif p_action = 'unlike' then
    update public.portrait_interactions
    set vote = 0, updated_at = now()
    where portrait_id = p_id and steam_hash = p_hash;
  elsif p_action = 'download' then
    update public.portrait_interactions
    set downloaded = true, updated_at = now()
    where portrait_id = p_id and steam_hash = p_hash;
  elsif p_action = 'apply' then
    update public.portrait_interactions
    set applied = true, downloaded = true, updated_at = now()
    where portrait_id = p_id and steam_hash = p_hash;
  else
    return false;
  end if;

  perform public.rav_refresh_portrait_stats(p_id);
  return true;
end;
$$;

-- Lock down direct access. Edge Functions use the service role and bypass RLS.
alter table public.portraits enable row level security;
alter table public.portrait_interactions enable row level security;
alter table public.portrait_reports enable row level security;
alter table public.banned_users enable row level security;
alter table public.whitelist enable row level security;

revoke all on public.portraits from anon, authenticated;
revoke all on public.portrait_interactions from anon, authenticated;
revoke all on public.portrait_reports from anon, authenticated;
revoke all on public.banned_users from anon, authenticated;
revoke all on public.whitelist from anon, authenticated;
revoke execute on function public.rav_refresh_portrait_stats(uuid) from anon, authenticated;
revoke execute on function public.rav_record_interaction(uuid, text, text) from anon, authenticated;

grant all on public.portraits to service_role;
grant all on public.portrait_interactions to service_role;
grant all on public.portrait_reports to service_role;
grant all on public.banned_users to service_role;
grant all on public.whitelist to service_role;
grant execute on function public.rav_refresh_portrait_stats(uuid) to service_role;
grant execute on function public.rav_record_interaction(uuid, text, text) to service_role;

-- Admin cheat sheet (run in SQL Editor):
--   insert into public.whitelist(steam_id64, note) values ('7656119xxxxxxxxxx', 'author')
--     on conflict (steam_id64) do nothing;
--   insert into public.banned_users(steam_id64, reason) values ('7656119xxxxxxxxxx', 'reason')
--     on conflict (steam_id64) do nothing;
--   update public.portraits set is_active = false, updated_at = now()
--     where id = '00000000-0000-0000-0000-000000000000';

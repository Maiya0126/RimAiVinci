# 云立绘库服务端

RimAiVinci 云端立绘库的部署说明。全部使用免费额度：

| 组件 | 用途 | 免费额度 |
| --- | --- | --- |
| Supabase Postgres | 元数据、点赞、举报、配额 | 500MB |
| Supabase Edge Functions | 上传校验、GitHub 写入 | 每月 50 万次调用 |
| GitHub 公开仓库 | 缩略图、预览图、条目 JSON、索引 | 公开仓库免费 |
| GitHub Actions | 每小时重建索引、清理隐藏条目 | 公开仓库免费 |
| GitHub Pages | 静态浏览页 | 1GB 站点、每月 100GB 流量 |
| jsDelivr 等 | 国内加速镜像 | 免费 |

不需要域名、服务器或付费套餐。

## 1. 创建 Supabase 项目

1. 在 https://supabase.com 创建免费项目，区域选新加坡或东京。
2. 打开 SQL Editor，执行 `supabase/schema.sql`。
3. 记下 Project URL 与 `service_role` key。**service_role key 只能放在服务端**。

## 2. 创建 GitHub 写入令牌

在 GitHub 创建一个 fine-grained personal access token：

- Repository access：只选 `Maiya0126/RimAiVinci-Portraits`
- Permissions：`Contents: Read and write`，再加 `Actions: Read and write`（用于上传后立即刷新索引）
- 有效期按需设置，过期后上传会失败，需要更新 Supabase 里的 secret

## 3. 部署 Edge Functions

三个函数位于 `supabase/functions/`：

- `portrait-upload`
- `portrait-interact`
- `portrait-report`

用 Supabase CLI 部署：

```bash
supabase functions deploy portrait-upload --no-verify-jwt
supabase functions deploy portrait-interact --no-verify-jwt
supabase functions deploy portrait-report --no-verify-jwt
```

也可以在 Dashboard 里逐个新建函数，粘贴对应的 `index.ts`，并把 Verify JWT 关掉。

### 函数 Secrets

在 Dashboard 的 Edge Functions Secrets 里添加：

| 名称 | 说明 |
| --- | --- |
| `GITHUB_TOKEN` | 第 2 步的令牌 |
| `STEAM_HASH_SECRET` | 随机字符串，用于生成匿名作者 ID，生成后不要改 |
| `GITHUB_REPO` | 可选，默认 `Maiya0126/RimAiVinci-Portraits` |
| `GITHUB_BRANCH` | 可选，默认 `main` |
| `DAILY_LIMIT` | 可选，每人每天上传数，默认 5 |
| `TOTAL_LIMIT` | 可选，每人总量，默认 50 |
| `GLOBAL_DAILY_LIMIT` | 可选，全库每天上传数，默认 100 |
| `GLOBAL_TOTAL_LIMIT` | 可选，全库总量，默认 20000 |

`SUPABASE_URL` 与 `SUPABASE_SERVICE_ROLE_KEY` 由 Supabase 自动注入，不需要手动添加。

## 4. 配置存储仓库 Actions Secrets

在 `Maiya0126/RimAiVinci-Portraits` 的 Settings → Secrets and variables → Actions 添加：

- `SUPABASE_URL`
- `SUPABASE_SERVICE_ROLE_KEY`

没有这两个 secret，`update-index.yml` 无法读取数据库，索引不会更新。

## 5. 工作流与 Pages

- `update-index.yml` 每小时重建 `index.json`。这个查询同时让 Supabase 免费项目保持活跃，避免 7 天无活动被暂停。
- `cleanup-orphaned.yml` 每天删除被隐藏超过 7 天的条目文件。
- Pages 已从 `main` 分支根目录开启，地址为 `https://maiya0126.github.io/RimAiVinci-Portraits/`。

## 6. 管理员操作

全部在 Supabase SQL Editor 执行，不需要额外管理面板。

白名单（跳过个人配额，仍受全库上限约束）：

```sql
insert into public.whitelist(steam_id64, note)
values ('7656119xxxxxxxxxx', 'author')
on conflict (steam_id64) do nothing;
```

封禁（优先级高于白名单）：

```sql
insert into public.banned_users(steam_id64, reason)
values ('7656119xxxxxxxxxx', 'reason')
on conflict (steam_id64) do nothing;
```

手动下架（7 天后文件自动删除）：

```sql
update public.portraits
set is_active = false, updated_at = now()
where id = '00000000-0000-0000-0000-000000000000';
```

SteamID64 可以从游戏的开发者工具里用「复制云端ID」拿到。

## 7. 客户端配置

客户端不需要任何密钥。把 `cloud-config.example.json` 复制为模组根目录的 `cloud-config.json`，然后填写：

```json
{
  "enabled": true,
  "functions_base": "https://<project-ref>.supabase.co/functions/v1",
  "mirror_owner": "Maiya0126",
  "mirror_repo": "RimAiVinci-Portraits",
  "mirror_branch": "main"
}
```

缺少这个文件或 `enabled` 为 `false` 时，云库标签自动隐藏，不会报红字。函数已关闭 JWT 校验，客户端不需要 anon key，也不需要在 DLL 里放任何密钥。

## 8. 联调检查

健康检查可以用浏览器直接打开：

```
https://<project-ref>.supabase.co/functions/v1/portrait-interact
```

返回 405 说明函数已部署。上传与举报需要 POST，建议先用游戏客户端实测。

## 9. 安全注意

- 不要把 `service_role` key、`GITHUB_TOKEN`、`STEAM_HASH_SECRET` 写进任何会公开的文件。
- 客户端 DLL、仓库、网页里都不需要这些值。
- 令牌泄露时立刻在 GitHub 撤销，并更新 Supabase secret。
- `STEAM_HASH_SECRET` 一旦更换，所有作者匿名 ID 会变化，配额与点赞记录会与新 ID 脱节，正常不要改。

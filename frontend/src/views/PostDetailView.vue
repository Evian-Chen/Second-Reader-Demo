<script setup lang="ts">
import { ArrowLeftIcon, BookOpenIcon, ChatBubbleLeftIcon, HeartIcon, PaperAirplaneIcon } from '@heroicons/vue/24/outline'
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { storeToRefs } from 'pinia'
import { useI18n } from 'vue-i18n'
import { notify } from '@/utils/toast'
import { errorMessage } from '@/i18n/errors'
import { secondReaderService } from '@/services/secondReaderService'
import type { CommentDto, ReadingPostDto, UserBookSummaryDto, PublicUserDto } from '@/api/types/secondReader'
import { useAuthStore } from '@/stores/auth'
import { useDemoDataStore } from '@/stores/demoData'
import { isDemoMode } from '@/config/demoMode'
import { demoBooks, demoPublicProfiles } from '@/data/demoMocks'
import { formatTimeAgo } from '@/utils/timeFormat'
import { decodeRouteGuid, encodeRouteGuid } from '@/utils/routeObfuscation'

const { t } = useI18n()
const route = useRoute()
const router = useRouter()
const authStore = useAuthStore()
const demoData = useDemoDataStore()
const { posts: demoPosts, demoPostRoots, demoPostReplies } = storeToRefs(demoData)

const post = ref<ReadingPostDto | null>(null)
const authorProfile = ref<PublicUserDto | null>(null)
const loading = ref(true)
const error = ref('')

const rootComments = ref<CommentDto[]>([])
const childComments = ref<CommentDto[]>([])
const expandedRepliesForRoot = ref<string | null>(null)
const newComment = ref('')
const replyOpenFor = ref<string | null>(null)
const replyText = ref('')

const isFollowing = ref(false)
const followBusy = ref(false)

const routePostId = computed(() => String(route.params.postId ?? ''))
const postId = computed(() => decodeRouteGuid(routePostId.value) ?? '')

const canAct = computed(() => isDemoMode || authStore.isLoggedIn)
const isSelf = computed(
  () => authStore.userProfile && post.value?.accountId === authStore.userProfile.accountId
)

const displayName = computed(() => {
  if (isDemoMode && post.value) {
    return demoPublicProfiles[post.value.accountId]?.displayName ?? post.value.accountId
  }
  return authorProfile.value?.userProfile?.displayName || post.value?.accountId || '—'
})

const embeddedBook = computed<UserBookSummaryDto | null>(() => {
  if (!post.value) return null
  const text = `${post.value.title} ${post.value.content}`.toLowerCase()
  return (
    demoBooks.find((b) => text.includes(b.title.toLowerCase()) || text.includes(b.author.toLowerCase())) ?? null
  )
})

const goEmbeddedBook = () => {
  const b = embeddedBook.value
  if (!b) {
    void router.push({ name: 'books' })
    return
  }
  void router.push({ name: 'book-detail', params: { userBookId: encodeRouteGuid(b.userBookId) } })
}

function makeComment(
  o: Pick<CommentDto, 'id' | 'content' | 'postId' | 'rootId'> & Partial<CommentDto>
): CommentDto {
  return {
    id: o.id,
    content: o.content,
    isDeleted: false,
    createdAt: o.createdAt ?? new Date().toISOString(),
    postId: o.postId,
    parentId: o.parentId ?? null,
    rootId: o.rootId,
    depth: o.depth ?? 0,
    childCommentCount: o.childCommentCount ?? 0,
    authorId: o.authorId ?? 'd',
    authorAccountId: o.authorAccountId ?? 'reader',
  }
}

const load = async () => {
  const id = postId.value
  if (!id) {
    error.value = t('posts.detail.notFound')
    loading.value = false
    return
  }
  loading.value = true
  error.value = ''
  try {
    if (isDemoMode) {
      const p = demoPosts.value.find((x) => x.id === id) ?? null
      post.value = p
      if (!p) {
        error.value = t('posts.detail.missing')
        return
      }
      authorProfile.value = null
      isFollowing.value = false
    } else {
      const { data: p } = await secondReaderService.getPostById(id)
      post.value = p
      try {
        const { data: u } = await secondReaderService.getUserByAccountId(p.accountId)
        authorProfile.value = u
      } catch {
        authorProfile.value = null
      }
      await refreshFollowState()
    }
    await loadRootComments(id)
    if (rootComments.value[0] && rootComments.value[0].childCommentCount > 0) {
      expandedRepliesForRoot.value = rootComments.value[0]!.id
      await loadChildComments(rootComments.value[0]!.id)
    }
  } catch (err) {
    error.value = errorMessage(err, 'posts.detail.loadFailed')
  } finally {
    loading.value = false
  }
}

async function refreshFollowState() {
  if (isDemoMode || !authStore.userProfile || !post.value) {
    isFollowing.value = isDemoMode
    return
  }
  if (post.value.accountId === authStore.userProfile.accountId) {
    isFollowing.value = false
    return
  }
  try {
    const { data } = await secondReaderService.getUserFollowings(authStore.userProfile.accountId)
    isFollowing.value = data.some((f) => f.followedAccountId === post.value!.accountId)
  } catch {
    isFollowing.value = false
  }
}

const loadRootComments = async (id: string) => {
  if (isDemoMode) {
    rootComments.value = demoPostRoots.value[id] ? [...demoPostRoots.value[id]!] : []
    return
  }
  const { data } = await secondReaderService.getPostComments(id)
  rootComments.value = data
}

const loadChildComments = async (rootId: string) => {
  if (isDemoMode) {
    childComments.value = demoPostReplies.value[rootId] ? [...demoPostReplies.value[rootId]!] : []
    return
  }
  const { data } = await secondReaderService.getChildComments(rootId)
  childComments.value = data
}

const expandReplies = async (root: CommentDto) => {
  if (expandedRepliesForRoot.value === root.id) {
    expandedRepliesForRoot.value = null
    childComments.value = []
  } else {
    expandedRepliesForRoot.value = root.id
    await loadChildComments(root.id)
  }
}

const like = async (delta: 1 | -1) => {
  if (!post.value) return
  if (isDemoMode) {
    demoData.bumpPostLike(post.value.id, delta)
    post.value = demoPosts.value.find((x) => x.id === post.value!.id) ?? post.value
    return
  }
  try {
    const { data } = await secondReaderService.likePost(post.value.id, delta)
    post.value = data
  } catch (err) {
    notify.error(errorMessage(err, 'posts.actionFailed'))
  }
}

const submitRootComment = async () => {
  if (!post.value || !newComment.value.trim()) {
    notify.warning(t('posts.detail.commentRequired'))
    return
  }
  if (!canAct.value) {
    void router.push('/login')
    return
  }
  if (isDemoMode) {
    const id = crypto.randomUUID()
    const row = makeComment({
      id,
      postId: post.value.id,
      rootId: id,
      content: newComment.value.trim(),
      authorAccountId: authStore.userProfile?.accountId ?? 'guest',
    })
    const list = demoPostRoots.value[post.value.id] ?? []
    demoPostRoots.value[post.value.id] = [...list, row]
    demoData.incrementCommentCount(post.value.id)
    newComment.value = ''
    rootComments.value = [...(demoPostRoots.value[post.value.id] ?? [])]
    const p2 = demoPosts.value.find((x) => x.id === post.value!.id)
    if (p2) post.value = { ...p2 }
    return
  }
  try {
    await secondReaderService.createComment({ content: newComment.value.trim(), postId: post.value.id })
    newComment.value = ''
    const { data: p } = await secondReaderService.getPostById(post.value.id)
    post.value = p
    await loadRootComments(post.value.id)
  } catch (err) {
    notify.error(errorMessage(err, 'posts.detail.commentFailed'))
  }
}

const submitReply = async (root: CommentDto) => {
  if (!replyText.value.trim() || !post.value || !canAct.value) {
    if (!canAct.value) void router.push('/login')
    return
  }
  if (isDemoMode) {
    const id = crypto.randomUUID()
    const row = makeComment({
      id,
      postId: post.value.id,
      parentId: root.id,
      rootId: root.id,
      content: replyText.value.trim(),
      authorAccountId: authStore.userProfile?.accountId ?? 'guest',
      depth: 1,
    })
    const list = demoPostReplies.value[root.id] ?? []
    demoPostReplies.value[root.id] = [...list, row]
    const roots = (demoPostRoots.value[post.value.id] ?? []).map((c) =>
      c.id === root.id ? { ...c, childCommentCount: c.childCommentCount + 1 } : c
    )
    demoPostRoots.value[post.value.id] = roots
    demoData.incrementCommentCount(post.value.id)
    replyText.value = ''
    replyOpenFor.value = null
    rootComments.value = [...(demoPostRoots.value[post.value.id] ?? [])]
    if (expandedRepliesForRoot.value === root.id) {
      childComments.value = [...(demoPostReplies.value[root.id] ?? [])]
    }
    const p2 = demoPosts.value.find((x) => x.id === post.value!.id)
    if (p2) post.value = { ...p2 }
    return
  }
  try {
    await secondReaderService.createComment({
      content: replyText.value.trim(),
      postId: post.value.id,
      parentId: root.id,
      rootId: root.id,
    })
    replyText.value = ''
    replyOpenFor.value = null
    const { data: p } = await secondReaderService.getPostById(post.value.id)
    post.value = p
    await loadRootComments(post.value.id)
    if (expandedRepliesForRoot.value === root.id) {
      await loadChildComments(root.id)
    }
  } catch (err) {
    notify.error(errorMessage(err, 'posts.detail.replyFailed'))
  }
}

/** 作者本人才會看到編輯 / 刪除（離線預覽不提供） */
const canManagePost = computed(() => !isDemoMode && !!isSelf.value)

const editPost = () => {
  if (!post.value) return
  void router.push({ name: 'post-edit', params: { postId: encodeRouteGuid(post.value.id) } })
}

const removePost = async () => {
  if (!post.value) return
  if (!window.confirm(t('posts.detail.deletePostConfirm'))) return
  try {
    await secondReaderService.deletePost(post.value.id)
    notify.success(t('posts.detail.postDeleted'))
    void router.push({ name: 'posts' })
  } catch (err) {
    notify.error(errorMessage(err, 'posts.detail.deleteFailed'))
  }
}

/** 正在編輯的留言（根留言或回覆共用一個編輯框） */
const editingCommentId = ref<string | null>(null)
const editCommentText = ref('')

const isOwnComment = (c: CommentDto) =>
  !isDemoMode && !!authStore.userProfile && c.authorAccountId === authStore.userProfile.accountId

const startEditComment = (c: CommentDto) => {
  editingCommentId.value = c.id
  editCommentText.value = c.content
}

const cancelEditComment = () => {
  editingCommentId.value = null
  editCommentText.value = ''
}

/** 留言變動後重新載入：貼文（計數）、根留言，以及目前展開的回覆 */
async function refreshAfterCommentChange() {
  if (!post.value) return
  const { data: p } = await secondReaderService.getPostById(post.value.id)
  post.value = p
  await loadRootComments(post.value.id)
  if (expandedRepliesForRoot.value) {
    await loadChildComments(expandedRepliesForRoot.value)
  }
}

const saveEditComment = async (c: CommentDto) => {
  const text = editCommentText.value.trim()
  if (!text) {
    notify.warning(t('posts.detail.commentRequired'))
    return
  }
  try {
    await secondReaderService.updateComment(c.id, text)
    cancelEditComment()
    await refreshAfterCommentChange()
  } catch (err) {
    notify.error(errorMessage(err, 'posts.detail.editFailed'))
  }
}

const removeComment = async (c: CommentDto) => {
  if (!window.confirm(t('posts.detail.deleteCommentConfirm'))) return
  try {
    await secondReaderService.deleteComment(c.id)
    notify.success(t('posts.detail.commentDeleted'))
    await refreshAfterCommentChange()
  } catch (err) {
    notify.error(errorMessage(err, 'posts.detail.deleteFailed'))
  }
}

const toggleFollow = async () => {
  if (isSelf.value || !post.value || isDemoMode) {
    if (isDemoMode) {
      isFollowing.value = !isFollowing.value
      notify.success(isFollowing.value ? t('posts.detail.demoFollowed') : t('posts.detail.demoUnfollowed'))
    }
    return
  }
  if (!authStore.isLoggedIn) {
    void router.push('/login')
    return
  }
  followBusy.value = true
  try {
    if (isFollowing.value) {
      await secondReaderService.unfollowUser(post.value.accountId)
      isFollowing.value = false
    } else {
      await secondReaderService.followUser(post.value.accountId)
      isFollowing.value = true
    }
  } catch (err) {
    notify.error(errorMessage(err, 'posts.actionFailed'))
  } finally {
    followBusy.value = false
  }
}

const goProfile = (accountId: string) => {
  void router.push({ name: 'user-profile', params: { accountId } })
}

function displayCommentAuthor(accountId: string) {
  if (isDemoMode) return demoPublicProfiles[accountId]?.displayName || accountId
  return accountId
}

const openReply = (root: CommentDto) => {
  if (!canAct.value) {
    void router.push('/login')
    return
  }
  replyOpenFor.value = replyOpenFor.value === root.id ? null : root.id
  replyText.value = ''
}

const repliesList = (c: CommentDto) => {
  if (expandedRepliesForRoot.value !== c.id) return []
  if (isDemoMode) return demoPostReplies.value[c.id] ?? []
  return childComments.value
}

watch(
  () => route.params.postId,
  () => {
    void load()
  }
)

onMounted(() => {
  void load()
})
</script>

<template>
  <div class="page">
    <button type="button" class="btn btn-text back" @click="router.back()"><ArrowLeftIcon class="icon-sm" />{{ t('common.actions.back') }}</button>

    <p v-if="error" class="error">{{ error }}</p>
    <p v-else-if="loading" class="state">{{ t('common.state.loading') }}</p>

    <template v-else-if="post">
      <article class="card stack">
        <div class="page-head">
          <div class="row">
            <button
              type="button"
              class="avatar"
              :aria-label="t('posts.card.viewProfile', { name: post.accountId })"
              @click="goProfile(post.accountId)"
            >
              {{ post.accountId.slice(0, 1).toUpperCase() }}
            </button>
            <div>
              <p class="dn">{{ displayName }}</p>
              <p class="faint">@{{ post.accountId }} · {{ formatTimeAgo(post.updatedAt) }}</p>
            </div>
          </div>
          <div class="row">
            <template v-if="canManagePost">
              <button type="button" class="btn btn-sm" @click="editPost">{{ t('posts.detail.edit') }}</button>
              <button type="button" class="btn btn-sm btn-danger" @click="removePost">{{ t('posts.detail.delete') }}</button>
            </template>
            <button
              v-if="!isSelf && (isDemoMode || authStore.isLoggedIn)"
              type="button"
              class="btn btn-sm"
              :disabled="followBusy"
              @click="toggleFollow"
            >
              {{ isFollowing ? (isDemoMode ? t('posts.detail.followed') : t('posts.detail.unfollow')) : t('posts.detail.follow') }}
            </button>
            <span v-else-if="!authStore.isLoggedIn && !isDemoMode" class="hint"> </span>
          </div>
        </div>

        <h1>{{ post.title }}</h1>
        <p class="pre">{{ post.content }}</p>

        <div class="embed" role="link" @click="goEmbeddedBook">
          <BookOpenIcon class="icon" />
          <div class="grow">
            <p class="e-t">{{ embeddedBook?.title ?? t('posts.detail.noBook') }}</p>
            <p class="faint">{{ embeddedBook?.author ?? t('posts.detail.browseBooks') }}</p>
          </div>
          <span class="btn btn-sm">{{ t('posts.detail.viewBook') }}</span>
        </div>

        <div class="row muted" @click.stop>
          <button type="button" class="btn btn-sm" :disabled="!canAct" :aria-label="t('posts.detail.like')" @click="like(1)">
            <HeartIcon class="icon-sm" />{{ post.likes }}
          </button>
          <span class="chip"><ChatBubbleLeftIcon class="icon-sm" />{{ post.commentCount }}</span>
        </div>
      </article>

      <section class="card stack" :aria-label="t('posts.detail.commentsLabel')">
        <h2>{{ t('posts.detail.commentsHeading', { n: post.commentCount }) }}</h2>
        <div v-if="canAct" class="comment">
          <div class="avatar">{{ (authStore.userProfile?.accountId || '?').slice(0, 1).toUpperCase() }}</div>
          <div class="grow stack">
            <textarea v-model="newComment" class="input" rows="2" :placeholder="t('posts.detail.commentPlaceholder')" />
            <button type="button" class="btn btn-primary btn-sm send" :disabled="loading" @click="submitRootComment">
              {{ t('posts.detail.sendComment') }} <PaperAirplaneIcon class="icon-sm" />
            </button>
          </div>
        </div>
        <p v-else class="muted">
          <button type="button" class="btn btn-text link" @click="router.push('/login')">{{ t('posts.detail.login') }}</button>
          {{ t('posts.detail.loginToComment') }}
        </p>

        <ul v-if="rootComments.length" class="list">
          <li v-for="c in rootComments" :key="c.id">
            <div class="comment">
              <button type="button" class="avatar avatar-sm" @click="goProfile(c.authorAccountId)">
                {{ c.authorAccountId.slice(0, 1).toUpperCase() }}
              </button>
              <div class="grow">
                <p class="c-name" @click="goProfile(c.authorAccountId)">
                  {{ displayCommentAuthor(c.authorAccountId) }}
                </p>
                <div v-if="editingCommentId === c.id" class="replybox">
                  <textarea v-model="editCommentText" rows="2" class="input" />
                  <div class="r-actions">
                    <button type="button" class="btn btn-sm" @click="cancelEditComment">{{ t('posts.detail.cancel') }}</button>
                    <button type="button" class="btn btn-primary btn-sm" @click="saveEditComment(c)">{{ t('posts.detail.save') }}</button>
                  </div>
                </div>
                <div v-else class="bubble">
                  <p class="c-txt">{{ c.content }}</p>
                </div>
                <p class="row faint">
                  <span>{{ formatTimeAgo(c.createdAt) }} ·</span>
                  <button type="button" class="btn btn-text c-act" @click="openReply(c)">{{ t('posts.detail.reply') }}</button>
                  <span class="c-dot">·</span>
                  <span class="c-act">{{ t('posts.detail.like') }}</span>
                  <template v-if="isOwnComment(c) && editingCommentId !== c.id">
                    <span class="c-dot">·</span>
                    <button type="button" class="btn btn-text c-act" @click="startEditComment(c)">{{ t('posts.detail.edit') }}</button>
                    <span class="c-dot">·</span>
                    <button type="button" class="btn btn-text btn-danger c-act" @click="removeComment(c)">{{ t('posts.detail.delete') }}</button>
                  </template>
                </p>
                <div v-if="c.childCommentCount > 0" class="subtoggle">
                  <button type="button" class="btn btn-text link" @click="expandReplies(c)">
                    {{ expandedRepliesForRoot === c.id ? t('posts.detail.collapseReplies') : t('posts.detail.expandReplies') }}
                  </button>
                </div>
                <ul v-if="expandedRepliesForRoot === c.id && repliesList(c).length" class="sublist">
                  <li v-for="ch in repliesList(c)" :key="ch.id" class="subli">
                    <p class="c-name sub">
                      {{ displayCommentAuthor(ch.authorAccountId) }} · {{ formatTimeAgo(ch.createdAt) }}
                    </p>
                    <div v-if="editingCommentId === ch.id" class="replybox">
                      <textarea v-model="editCommentText" rows="2" class="input" />
                      <div class="r-actions">
                        <button type="button" class="btn btn-sm" @click="cancelEditComment">{{ t('posts.detail.cancel') }}</button>
                        <button type="button" class="btn btn-primary btn-sm" @click="saveEditComment(ch)">{{ t('posts.detail.save') }}</button>
                      </div>
                    </div>
                    <div v-else class="bubble sub">
                      <p class="c-txt">{{ ch.content }}</p>
                    </div>
                    <p v-if="isOwnComment(ch) && editingCommentId !== ch.id" class="row faint">
                      <button type="button" class="btn btn-text c-act" @click="startEditComment(ch)">{{ t('posts.detail.edit') }}</button>
                      <span class="c-dot">·</span>
                      <button type="button" class="btn btn-text btn-danger c-act" @click="removeComment(ch)">{{ t('posts.detail.delete') }}</button>
                    </p>
                  </li>
                </ul>
                <div v-if="replyOpenFor === c.id" class="replybox">
                  <textarea v-model="replyText" rows="2" class="input" :placeholder="t('posts.detail.replyPlaceholder')" />
                  <div class="r-actions">
                    <button type="button" class="btn btn-sm" @click="replyOpenFor = null">{{ t('posts.detail.cancel') }}</button>
                    <button type="button" class="btn btn-primary btn-sm" @click="submitReply(c)">{{ t('posts.detail.send') }}</button>
                  </div>
                </div>
              </div>
            </div>
          </li>
        </ul>
        <p v-else class="state"><ChatBubbleLeftIcon class="icon" />{{ t('posts.detail.noComments') }}</p>
      </section>
    </template>
  </div>
</template>

<style scoped>
.embed {
  display: flex;
  align-items: center;
  gap: var(--space-3);
  padding: var(--space-3);
  border: 1px solid var(--border);
  border-radius: var(--radius-sm);
  background: var(--surface-2);
  cursor: pointer;
}
.e-t,
.dn {
  font-size: var(--fs-sm);
  font-weight: 700;
}
.comment {
  display: flex;
  align-items: flex-start;
  gap: var(--space-2);
}
.send {
  align-self: flex-end;
}
.c-name {
  margin-bottom: var(--space-1);
  font-size: var(--fs-sm);
  font-weight: 700;
  cursor: pointer;
}
.c-name.sub {
  cursor: default;
  font-size: var(--fs-xs);
}
.bubble {
  padding: var(--space-2) var(--space-3);
  border-radius: var(--radius);
  background: var(--surface-2);
}
.c-txt {
  font-size: var(--fs-sm);
  white-space: pre-wrap;
  word-break: break-word;
}
.c-act {
  font-size: var(--fs-xs);
}
.link {
  color: var(--info-text);
}
.sublist {
  display: flex;
  flex-direction: column;
  gap: var(--space-2);
  margin-top: var(--space-2);
  padding-left: var(--space-3);
  border-left: 2px solid var(--border);
}
.replybox {
  display: flex;
  flex-direction: column;
  gap: var(--space-2);
  margin-top: var(--space-2);
}
.r-actions {
  display: flex;
  justify-content: flex-end;
  gap: var(--space-2);
}
</style>

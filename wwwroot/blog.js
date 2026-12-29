(() => {
  'use strict';

  const indexView = document.getElementById('blog-index-view');
  const articleView = document.getElementById('blog-article-view');
  const composerView = document.getElementById('blog-composer-view');
  const postsGrid = document.getElementById('posts-grid');
  const openComposerBtn = document.getElementById('open-composer-btn');

  const articleFocusTarget = document.getElementById('article-focus-target');
  const articleCategoryBadge = document.getElementById('article-category-badge');
  const articleMetaTop = document.getElementById('article-meta-top');
  const articleTitle = document.getElementById('article-title');
  const articleSummary = document.getElementById('article-summary');
  const articleAuthor = document.getElementById('article-author');
  const articleRole = document.getElementById('article-role');
  const articleBody = document.getElementById('article-body');
  const articleLinkedInShare = document.getElementById('article-linkedin-share');
  const articleCopyLink = document.getElementById('article-copy-link');
  const backToBlogLink = document.getElementById('back-to-blog-link');

  const cancelComposerLink = document.getElementById('cancel-composer-link');
  const footerComposeLink = document.getElementById('footer-compose-link');
  const composerForm = document.getElementById('composer-form');
  const composerError = document.getElementById('composer-error');
  const publishPostBtn = document.getElementById('publish-post-btn');

  function getSlugFromLocation() {
    const pathMatch = window.location.pathname.match(/^\/blog\/([^/]+)\/?$/i);
    if (pathMatch && pathMatch[1]) {
      return decodeURIComponent(pathMatch[1]);
    }
    const params = new URLSearchParams(window.location.search);
    return params.get('post');
  }

  function isComposeMode() {
    return new URLSearchParams(window.location.search).get('compose') === '1';
  }

  function showOnly(targetSection) {
    indexView.hidden = targetSection !== indexView;
    articleView.hidden = targetSection !== articleView;
    composerView.hidden = targetSection !== composerView;
    window.scrollTo({ top: 0, behavior: 'instant' });
  }

  function buildPostCard(post, isFeatured) {
    const article = document.createElement('article');
    article.className = isFeatured ? 'post-card post-card-featured' : 'post-card';

    const top = document.createElement('div');
    top.className = 'dossier-top';

    const meta = document.createElement('span');
    meta.className = 'case-id';
    meta.textContent = `${post.date} · ${post.readTime}`;

    const badge = document.createElement('span');
    badge.className = 'stamp stamp-neutral';
    badge.textContent = post.category;

    top.append(meta, badge);

    const h2 = document.createElement('h2');
    h2.className = 'post-card-title';
    const link = document.createElement('a');
    link.href = `/blog/${encodeURIComponent(post.slug)}`;
    link.textContent = post.title;
    link.addEventListener('click', (e) => {
      e.preventDefault();
      navigateToPost(post.slug);
    });
    h2.appendChild(link);

    const summary = document.createElement('p');
    summary.className = 'post-card-summary';
    summary.textContent = post.summary;

    const footer = document.createElement('div');
    footer.className = 'post-card-footer';

    const byline = document.createElement('span');
    byline.className = 'post-byline-mini';
    byline.textContent = `${post.author} · ${post.role}`;

    const readLink = document.createElement('a');
    readLink.href = `/blog/${encodeURIComponent(post.slug)}`;
    readLink.className = 'post-read-more';
    readLink.textContent = 'Read Dispatch →';
    readLink.addEventListener('click', (e) => {
      e.preventDefault();
      navigateToPost(post.slug);
    });

    footer.append(byline, readLink);
    article.append(top, h2, summary, footer);
    return article;
  }

  async function loadIndex() {
    showOnly(indexView);
    document.title = 'Editorial Dispatches on Velocity & Clean Abstractions | codiculture.dev';

    try {
      const resp = await fetch('/api/posts');
      if (!resp.ok) throw new Error('Could not load dispatches.');
      const posts = await resp.json();
      const cards = posts.map((p, idx) => buildPostCard(p, idx === 0));
      postsGrid.replaceChildren(...cards);
    } catch {
      const p = document.createElement('p');
      p.textContent = 'Unable to load editorial dispatches right now.';
      postsGrid.replaceChildren(p);
    }
  }

  async function loadPost(slug, focusArticle = false) {
    try {
      const resp = await fetch(`/api/posts/${encodeURIComponent(slug)}`);
      if (!resp.ok) throw new Error('Dispatch not found');
      const post = await resp.json();

      articleCategoryBadge.textContent = post.category;
      articleMetaTop.textContent = `${post.date} · ${post.readTime.toUpperCase()}`;
      articleTitle.textContent = post.title;
      articleSummary.textContent = post.summary;
      articleAuthor.textContent = post.author;
      articleRole.textContent = post.role;

      // HtmlBody is strictly HTML-encoded & server-rendered from Markdown by BlogService
      articleBody.innerHTML = post.htmlBody;

      const canonicalUrl = `${window.location.origin}/blog/${encodeURIComponent(post.slug)}`;
      articleLinkedInShare.href = `https://www.linkedin.com/sharing/share-offsite/?url=${encodeURIComponent(canonicalUrl)}`;
      articleCopyLink.dataset.url = canonicalUrl;

      document.title = `${post.title} | codiculture.dev Editorial`;
      showOnly(articleView);
      if (focusArticle) {
        articleFocusTarget.focus();
      }
    } catch {
      await loadIndex();
    }
  }

  function navigateToPost(slug) {
    history.pushState({ slug }, '', `/blog/${encodeURIComponent(slug)}`);
    loadPost(slug, true);
  }

  function navigateToIndex() {
    history.pushState({}, '', '/blog');
    loadIndex();
  }

  function navigateToComposer() {
    history.pushState({ compose: true }, '', '/blog?compose=1');
    composerError.hidden = true;
    showOnly(composerView);
    document.getElementById('post-title').focus();
  }

  backToBlogLink.addEventListener('click', (e) => {
    e.preventDefault();
    navigateToIndex();
  });

  cancelComposerLink.addEventListener('click', (e) => {
    e.preventDefault();
    navigateToIndex();
  });

  openComposerBtn.addEventListener('click', navigateToComposer);
  footerComposeLink.addEventListener('click', (e) => {
    e.preventDefault();
    navigateToComposer();
  });

  articleCopyLink.addEventListener('click', async () => {
    const url = articleCopyLink.dataset.url || window.location.href;
    try {
      await navigator.clipboard.writeText(url);
      articleCopyLink.textContent = 'Copied!';
      setTimeout(() => { articleCopyLink.textContent = 'Copy Link'; }, 1600);
    } catch {
      articleCopyLink.textContent = 'Copy from URL bar';
    }
  });

  composerForm.addEventListener('submit', async (e) => {
    e.preventDefault();
    composerError.hidden = true;
    publishPostBtn.disabled = true;
    publishPostBtn.textContent = 'Publishing Dispatch…';

    const adminKey = document.getElementById('post-admin-key').value.trim();
    const payload = {
      title: document.getElementById('post-title').value.trim(),
      author: document.getElementById('post-author').value.trim(),
      role: document.getElementById('post-role').value.trim(),
      category: document.getElementById('post-category').value.trim(),
      summary: document.getElementById('post-summary').value.trim(),
      markdown: document.getElementById('post-markdown').value
    };

    try {
      const resp = await fetch('/api/posts', {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          'X-Blog-Admin-Key': adminKey
        },
        body: JSON.stringify(payload)
      });

      if (resp.status === 503) {
        throw new Error('BLOG_ADMIN_KEY is not set in .env on the server yet. Set BLOG_ADMIN_KEY in .env (or add .md files directly to Content/Posts/ in Git).');
      }
      if (resp.status === 401) {
        throw new Error('Invalid BLOG_ADMIN_KEY.');
      }

      const data = await resp.json();
      if (!resp.ok) {
        throw new Error(data.error || `Publish failed with HTTP ${resp.status}`);
      }

      composerForm.reset();
      navigateToPost(data.slug);
    } catch (err) {
      composerError.textContent = err.message || 'Could not publish dispatch.';
      composerError.hidden = false;
    } finally {
      publishPostBtn.disabled = false;
      publishPostBtn.textContent = 'Publish Dispatch';
    }
  });

  async function checkPublishingEnabled() {
    try {
      const resp = await fetch('/api/health');
      if (!resp.ok) return;
      const data = await resp.json();
      if (data.blogPublishingConfigured) {
        openComposerBtn.hidden = false;
      }
    } catch {
      // Ignore
    }
  }

  function routeCurrentUrl() {
    if (isComposeMode()) {
      showOnly(composerView);
      return;
    }
    const slug = getSlugFromLocation();
    if (slug) {
      loadPost(slug, false);
    } else {
      loadIndex();
    }
  }

  window.addEventListener('popstate', routeCurrentUrl);

  checkPublishingEnabled();
  routeCurrentUrl();
})();

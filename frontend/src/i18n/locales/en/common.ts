/** Shared strings; page-specific strings live in their own namespace file */
export default {
  appName: 'Black & White Books',
  actions: {
    confirm: 'OK',
    cancel: 'Cancel',
    save: 'Save',
    delete: 'Delete',
    edit: 'Edit',
    close: 'Close',
    back: 'Back',
    retry: 'Retry',
    submit: 'Submit',
    search: 'Search',
    loadMore: 'Load more',
  },
  state: {
    loading: 'Loading…',
    loadingMore: 'Loading more…',
    empty: 'Nothing here',
    end: 'You have reached the end',
    retryLoad: 'Failed to load. Tap to retry',
    waking: 'Waking up the server. The first load can take about 30 seconds…',
    demoOnly: 'DEMO mode: no backend, so nothing was sent',
  },
  time: {
    justNow: 'Just now',
    minutesAgo: '{n} min ago',
    hoursAgo: '{n} h ago',
    daysAgo: '{n} d ago',
  },
  imageInvalid: 'This image could not be read. Please use a JPG, PNG or WebP file.',
  currency: 'NT$ {amount}',
  theme: {
    toDark: 'Switch to dark mode',
    toLight: 'Switch to light mode',
  },
  language: {
    label: 'Language',
    'zh-TW': '繁體中文',
    en: 'English',
  },
}

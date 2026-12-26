import { element, icon } from './dom.js';

const chartDays = 30;
const newLinkDays = 7;
const unusedDays = 30;
const shownCodeLength = 13;
const dayFormat = new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'long' });
const longDayFormat = new Intl.DateTimeFormat('en-GB', { weekday: 'long', day: 'numeric', month: 'long' });
const longWeekdayFormat = new Intl.DateTimeFormat('en-GB', { weekday: 'long' });
const weekdayFormat = new Intl.DateTimeFormat('en-GB', { weekday: 'short' });
const dateTimeFormat = new Intl.DateTimeFormat('en-GB', {
  day: 'numeric', month: 'long', year: 'numeric', hour: '2-digit', minute: '2-digit'
});

const shortUrl = url => url.replace(/^https?:\/\/(www\.)?/i, '').replace(/\/$/, '');
const clicks = count => `${count.toLocaleString('en-GB')} ${count === 1 ? 'click' : 'clicks'}`;
const sum = days => days.reduce((total, day) => total + day.count, 0);
export const isPastExpiry = link => link.expiresAt !== null && new Date(link.expiresAt) <= new Date();

const endReason = link => isPastExpiry(link)
  ? `expired on ${dayFormat.format(new Date(link.expiresAt))}`
  : `${link.clickCount} of ${link.clickLimit} clicks used`;

function dateKey(date) {
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}

function lastDays(link, length) {
  const counts = new Map(link.dailyClicks.map(day => [day.date, day.count]));
  const today = new Date();
  return Array.from({ length }, (_, index) => {
    const date = new Date(today.getFullYear(), today.getMonth(), today.getDate() - length + 1 + index);
    return { date, count: counts.get(dateKey(date)) ?? 0 };
  });
}

function names(link) {
  const url = shortUrl(link.targetUrl);
  const domain = new URL(link.targetUrl).hostname.replace(/^www\./, '');
  return link.title.toLowerCase().replace(/^www\./, '') === domain
    ? { title: url, url: null }
    : { title: link.title, url };
}

function lastOpened(link) {
  if (link.clickCount === 0) {
    return { text: 'never', title: null, date: '' };
  }

  const last = link.dailyClicks.findLast(day => day.count > 0);
  if (!last) {
    return { text: '30+ days ago', title: null, date: '0' };
  }

  const [year, month, day] = last.date.split('-').map(Number);
  const date = new Date(year, month - 1, day);
  const now = new Date();
  const days = Math.round((new Date(now.getFullYear(), now.getMonth(), now.getDate()) - date) / 86400000);
  const text = days <= 0 ? 'today'
    : days === 1 ? 'yesterday'
      : days === 2 ? '2 days ago'
        : days < 7 ? longWeekdayFormat.format(date)
          : days < 14 ? 'last week'
            : days < 28 ? `${Math.floor(days / 7)} weeks ago`
              : 'last month';
  return { text, title: longDayFormat.format(date), date: last.date };
}

export const lastOpenedDate = link => lastOpened(link).date;

const recentClicks = link => sum(lastDays(link, chartDays));

export function mostUsed(links, count) {
  return links
    .filter(link => link.isActive && recentClicks(link) > 0)
    .sort((a, b) => recentClicks(b) - recentClicks(a) || b.clickCount - a.clickCount)
    .slice(0, count);
}

const isPinned = link => Number.isInteger(link.pinOrder);

export function pinnedLinks(links) {
  return links.filter(isPinned).sort((a, b) => a.pinOrder - b.pinOrder);
}

export function quickLink(link, index) {
  return element('a', {
    class: `box quick ${link.tag?.color ?? ''}${link.isActive ? '' : ' ended'}`,
    href: `/${link.code}`,
    target: '_blank',
    rel: 'noreferrer',
    title: `Open /${link.code}. To move it, drag it or press Ctrl + ← →`,
    'aria-keyshortcuts': 'Control+ArrowLeft Control+ArrowRight',
    'data-key': `quick-${link.id}`,
    'data-id': link.id
  },
    element('span', { class: 'quick-head' },
      element('strong', {}, `/${link.code}`),
      element('span', { class: 'quick-number', 'aria-hidden': 'true' }, String(index + 1))),
    element('span', { class: 'quick-title' }, names(link).title));
}

export function linksToReview(links) {
  const oldest = Date.now() - unusedDays * 86400000;
  return {
    expired: links.filter(link => !link.isActive),
    unused: links.filter(link => link.isActive && link.clickCount === 0 && Date.parse(link.createdAt) < oldest)
  };
}

export function reviewSection(name, reason, rows) {
  return element('section', {},
    element('div', { class: 'review-head' }, element('h3', {}, name), element('span', { class: 'muted' }, reason)),
    element('ul', { class: 'box rows' }, ...rows));
}

export function reviewRow(link, { onExtend, onDelete }) {
  const { title, url } = names(link);
  return element('li', { class: 'review-row' },
    codeLink(link),
    rowText(title, link.isActive ? url : endReason(link).replace(/^e/, 'E')),
    onExtend && element('button', { type: 'button', class: 'box button', 'data-key': `extend-${link.id}`, onclick: onExtend },
      isPastExpiry(link) ? 'Extend' : 'Raise limit'),
    element('button', { type: 'button', class: 'box button delete', 'data-key': `remove-${link.id}`, onclick: onDelete }, 'Delete'));
}

export function groupLinkRow(link, onRemove) {
  const { title, url } = names(link);
  return element('li', { class: 'group-row' },
    codeLink(link),
    rowText(title, link.isActive ? url : `No longer opens: ${endReason(link)}`),
    element('button', {
      type: 'button',
      class: 'plain',
      title: 'Remove from group',
      'aria-label': `Remove /${link.code} from the group`,
      onclick: onRemove
    }, icon('close')));
}

export function totals(links) {
  const total = (label, value) => element('div', {}, element('dt', { class: 'muted' }, label), element('dd', {}, value.toLocaleString('en-GB')));
  return [
    total('Links', links.length),
    total('Clicks in 30 days', links.reduce((count, link) => count + recentClicks(link), 0)),
    total('All clicks', links.reduce((count, link) => count + link.clickCount, 0))
  ];
}

function rowText(title, note) {
  return element('div', { class: 'row-text' },
    element('strong', {}, title),
    note ? element('span', { class: 'muted' }, note) : null);
}

function chart(link) {
  const age = (Date.now() - new Date(link.createdAt)) / 86400000;
  const isNew = age < newLinkDays;
  const days = lastDays(link, isNew ? newLinkDays : chartDays);
  const total = sum(days);
  const highest = Math.max(1, ...days.map(day => day.count));
  const today = days.length - 1;

  const label = element('span');
  const value = element('span');
  const show = (text, count) => {
    label.textContent = text;
    value.textContent = clicks(count);
  };
  const showTotal = () => show(`Last ${days.length} days`, total);
  showTotal();

  const columns = days.map((day, index) => {
    const bar = element('span', { class: 'bar' });
    bar.style.height = `${(day.count / highest) * 100}%`;
    return element('div', {
      class: day.count ? 'day' : 'day zero',
      onpointerenter: () => show(index === today ? 'Today' : longDayFormat.format(day.date), day.count)
    },
      element('div', { class: 'plot' }, isNew && day.count ? element('span', { class: 'count' }, String(day.count)) : null, bar),
      isNew ? element('span', { class: 'day-name' }, index === today ? 'today' : weekdayFormat.format(day.date)) : null);
  });

  const last = lastOpened(link);
  return element('div', {},
    element('div', { class: 'chart-head' }, label, value),
    total === 0
      ? element('p', { class: 'chart-empty muted' }, 'No clicks in this period yet')
      : element('div', {
        class: `chart${isNew ? ' week' : ''}`,
        role: 'img',
        'aria-label': `${clicks(total)} in the last ${days.length} days. ${days
          .filter(day => day.count)
          .map(day => `${dayFormat.format(day.date)}: ${day.count}`)
          .join(', ')}`,
        onpointerleave: showTotal
      }, ...columns),
    element('p', { class: 'last-opened muted', title: last.title }, `Last opened: ${last.text}`));
}

export function codeLink(link, selected = false) {
  const color = link.tag?.color ?? (selected ? 'accent' : '');
  return element('a', {
    class: `code ${color}${link.isActive ? '' : ' ended'}`,
    href: `/${link.code}`,
    target: '_blank',
    rel: 'noreferrer',
    title: `Open /${link.code}`,
    'data-key': `code-${link.id}`
  }, `/${link.code}`);
}

export function linkRow(link, { selected, selecting, checked, onSelect, onCheck }) {
  const { title, url } = names(link);
  const last = lastOpened(link);
  const isLong = link.code.length > shownCodeLength;
  const code = codeLink(link, selected);
  if (isLong) {
    code.textContent = `/${link.code.slice(0, shownCodeLength - 1)}…`;
    code.setAttribute('aria-label', `/${link.code}`);
  }

  return element('li', { class: `link${selected ? ' selected' : ''}${link.isActive ? '' : ' expired'}` },
    selecting && element('input', {
      type: 'checkbox',
      class: 'check',
      checked,
      'aria-label': `Select /${link.code}`,
      'data-key': `check-${link.id}`,
      onchange: event => onCheck(event.currentTarget.checked)
    }),
    code,
    element('button', {
      type: 'button',
      class: 'link-info',
      'aria-pressed': String(selected),
      'data-key': `select-${link.id}`,
      onclick: selecting ? () => onCheck(!checked) : onSelect
    },
      element('span', { class: 'title' }, title),
      url ? element('span', { class: 'url' }, url) : null),
    element('span', { class: 'link-tag', title: link.tag?.name }, link.tag?.name ?? ''),
    element('span', { class: 'link-last', title: link.isActive ? last.title : endReason(link) },
      link.isActive ? last.text : isPastExpiry(link) ? 'Expired' : 'Used up'),
    element('span', { class: 'link-clicks' }, link.clickCount ? clicks(link.clickCount) : 'No clicks'));
}

function detailField(label, value, key, onEdit) {
  return element('button', { type: 'button', class: 'detail-field', 'data-key': key, title: `Change ${label.toLowerCase()}`, onclick: onEdit },
    element('span', { class: 'muted' }, label),
    element('span', { class: 'detail-value' }, value));
}

function setting(label, description, active, onToggle, key) {
  return element('div', { class: 'setting' },
    element('div', {}, element('span', {}, label), element('span', { class: 'muted' }, description)),
    element('button', {
      type: 'button',
      class: 'switch',
      role: 'switch',
      'aria-checked': String(active),
      'aria-label': label,
      'data-key': key,
      onclick: onToggle
    }));
}

function iconButton(name, label, key, onClick, style = '') {
  return element('button', {
    type: 'button',
    class: `box button ${style}`,
    'aria-label': label,
    title: label,
    'data-key': key,
    onclick: onClick
  }, icon(name));
}

export function linkDetail(link, groups, actions) {
  const { title, url } = names(link);
  const hasLimit = link.clickLimit !== null;
  const hasExpiry = link.expiresAt !== null;

  let progress = null;
  if (hasLimit) {
    const bar = element('span');
    bar.style.width = `${Math.min(100, (link.clickCount / link.clickLimit) * 100)}%`;
    progress = element('div', { class: 'progress', 'aria-hidden': 'true' }, bar);
  }

  return [
    element('div', { class: 'detail-head' },
      codeLink(link, true),
      iconButton('pin', isPinned(link) ? 'Unpin' : 'Pin to the top', 'pin', actions.onPin, isPinned(link) ? 'accent' : '')),
    element('div', { class: 'detail-actions' },
      element('a', {
        class: 'box button accent',
        href: `/${link.code}`,
        target: '_blank',
        rel: 'noreferrer',
        'data-key': 'open'
      }, icon('open'), 'Open'),
      iconButton('copy', 'Copy', 'copy', actions.onCopy),
      iconButton('qr', 'Show QR code', 'qr', actions.onQr),
      iconButton('delete', 'Delete', 'delete', actions.onDelete, 'delete')),
    link.isActive ? null : element('p', { class: 'notice' }, icon('alert'), element('span', {},
      isPastExpiry(link)
        ? 'Expired: remove the expiry date to reactivate it'
        : 'Used up: remove the limit to reactivate it')),
    detailField('Title', title, 'edit-title', () => actions.onEdit('title')),
    detailField('Address', url ?? title, 'edit-address', () => actions.onEdit('targetUrl')),
    element('div', { class: 'detail-pair' },
      detailField('Tag', link.tag?.name ?? 'None', 'edit-tag', event => actions.onTag(event.currentTarget)),
      detailField('Groups', groups.length ? groups.map(group => `/${group.name}`).join(', ') : 'None', 'edit-groups',
        event => actions.onGroup(event.currentTarget))),
    element('div', { class: 'detail-setting' },
      setting('Accept an extra part', link.acceptsExtra ? `/${link.code}/page opens a page inside it` : 'Off',
        link.acceptsExtra, actions.onToggleExtra, 'toggle-extra')),
    element('div', { class: 'detail-setting' },
      setting('Click limit', hasLimit ? `${link.clickCount} of ${link.clickLimit} used` : 'No limit',
        hasLimit, actions.onToggleLimit, 'toggle-limit'),
      progress),
    element('div', { class: 'detail-setting' },
      setting('Expires', hasExpiry ? dateTimeFormat.format(new Date(link.expiresAt)) : 'Never',
        hasExpiry, actions.onToggleExpiry, 'toggle-expiry')),
    chart(link)
  ].filter(Boolean);
}

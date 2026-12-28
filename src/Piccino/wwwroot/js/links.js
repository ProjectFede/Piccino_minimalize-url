import { element, icon } from './dom.js';

const recentDays = 30;
const chartDays = 7;
const unusedDays = 7;
const shownCodeLength = 13;
const dayFormat = new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'long' });
const longDayFormat = new Intl.DateTimeFormat('en-GB', { weekday: 'long', day: 'numeric', month: 'long' });
const longWeekdayFormat = new Intl.DateTimeFormat('en-GB', { weekday: 'long' });
const weekdayFormat = new Intl.DateTimeFormat('en-GB', { weekday: 'short' });
const dateTimeFormat = new Intl.DateTimeFormat('en-GB', {
  day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit'
});

export const shortUrl = url => url.replace(/^https?:\/\/(www\.)?/i, '').replace(/\/$/, '');
const clicks = count => `${count.toLocaleString('en-GB')} ${count === 1 ? 'click' : 'clicks'}`;
const sum = days => days.reduce((total, day) => total + day.count, 0);
export const isPastExpiry = link => link.expiresAt !== null && new Date(link.expiresAt) <= new Date();

export const endReason = link => isPastExpiry(link)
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

export function dayText(date) {
  const now = new Date();
  const day = new Date(date.getFullYear(), date.getMonth(), date.getDate());
  const days = Math.round((new Date(now.getFullYear(), now.getMonth(), now.getDate()) - day) / 86400000);
  return days <= 0 ? 'today'
    : days === 1 ? 'yesterday'
      : days === 2 ? '2 days ago'
        : days < 7 ? longWeekdayFormat.format(date)
          : days < 14 ? 'last week'
            : days < 28 ? `${Math.floor(days / 7)} weeks ago`
              : 'last month';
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
  return { text: dayText(date), title: longDayFormat.format(date), date: last.date };
}

export const lastOpenedDate = link => lastOpened(link).date;

const recentClicks = link => sum(lastDays(link, recentDays));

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
  const isBroken = link => link.isActive && Number.isInteger(link.checkError);
  return {
    broken: links.filter(isBroken),
    expired: links.filter(link => !link.isActive),
    unused: links.filter(link =>
      link.isActive && !isBroken(link) && !link.isKept && link.clickCount === 0 && Date.parse(link.createdAt) < oldest)
  };
}

export const checkNote = link =>
  `${link.checkError ? `Error ${link.checkError}` : 'No answer'}, checked ${dayText(new Date(link.checkedAt))}`;
export const endNote = link => endReason(link).replace(/^e/, 'E');

export function reviewSection(name, reason, rows) {
  return element('section', {},
    element('div', { class: 'review-head' }, element('h3', {}, name), element('span', { class: 'muted' }, reason)),
    element('ul', { class: 'box rows' }, ...rows));
}

export function reviewRow(link, { note, fix, onFix, onDelete }) {
  const { title, url } = names(link);
  return element('li', { class: 'review-row' },
    codeLink(link),
    rowText(title, note ?? url),
    element('button', { type: 'button', class: 'box button', 'data-key': `fix-${link.id}`, onclick: onFix }, fix),
    element('button', { type: 'button', class: 'box button delete', 'data-key': `remove-${link.id}`, onclick: onDelete }, 'Delete'));
}

export function groupLinkRow(link, onRemove) {
  const { title, url } = names(link);
  const code = codeLink(link);
  code.draggable = false;
  return element('li', { class: 'group-row', draggable: 'true', 'data-id': link.id },
    element('button', {
      type: 'button',
      class: 'group-grip',
      title: 'Drag to move, or press ↑ ↓',
      'aria-label': `Move /${link.code}`,
      'aria-keyshortcuts': 'ArrowUp ArrowDown',
      'data-key': `move-${link.id}`
    }, icon('grip')),
    code,
    rowText(title, link.isActive ? url : `No longer opens: ${endReason(link)}`),
    element('button', {
      type: 'button',
      class: 'plain',
      title: 'Remove from group',
      'aria-label': `Remove /${link.code} from the group`,
      onclick: onRemove
    }, icon('close')));
}

export function overview(links) {
  const total = (label, value) => element('div', {}, element('dt', { class: 'muted' }, label), element('dd', {}, value.toLocaleString('en-GB')));
  const days = links.map(link => lastDays(link, recentDays))
    .reduce((totals, linkDays) => totals.map((count, index) => count + linkDays[index].count), Array(recentDays).fill(0));
  const highest = Math.max(1, ...days);
  const recent = days.reduce((count, day) => count + day, 0);

  return [
    element('h3', {}, 'All links'),
    element('dl', { class: 'totals' },
      total('Links', links.length),
      total('Clicks in 30 days', recent),
      total('All clicks', links.reduce((count, link) => count + link.clickCount, 0))),
    element('div', { class: 'overview-chart', role: 'img', 'aria-label': `${clicks(recent)} in the last 30 days` },
      ...days.map(count => {
        const bar = element('span', {});
        bar.style.height = `${(count / highest) * 100}%`;
        return bar;
      })),
    element('div', { class: 'overview-days muted' }, element('span', {}, '30 days ago'), element('span', {}, 'today'))
  ];
}

function rowText(title, note) {
  return element('div', { class: 'row-text' },
    element('strong', {}, title),
    note ? element('span', { class: 'muted' }, note) : null);
}

function usage(link) {
  const days = lastDays(link, chartDays);
  const total = sum(days);
  const highest = Math.max(1, ...days.map(day => day.count));
  const last = lastOpened(link);

  const columns = days.map((day, index) => {
    const bar = element('span', { class: 'bar' });
    bar.style.height = `${(day.count / highest) * 100}%`;
    return element('div', { class: day.count ? 'day' : 'day zero' },
      element('div', { class: 'plot' }, day.count ? element('span', { class: 'count' }, String(day.count)) : null, bar),
      element('span', { class: 'day-name' }, index === days.length - 1 ? 'today' : weekdayFormat.format(day.date)));
  });

  return element('div', { class: 'usage' },
    element('div', { class: 'usage-head' },
      element('strong', {}, `${clicks(link.clickCount)} in total`),
      element('span', { class: 'muted', title: last.title }, `Last: ${last.text}`)),
    total === 0
      ? element('p', { class: 'chart-empty muted' }, 'No clicks in the last 7 days')
      : element('div', {
        class: 'chart',
        role: 'img',
        'aria-label': `${clicks(total)} in the last 7 days. ${days
          .filter(day => day.count)
          .map(day => `${dayFormat.format(day.date)}: ${day.count}`)
          .join(', ')}`
      }, ...columns));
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
    element('span', { class: 'link-tag', title: link.tag?.name },
      link.tag
        ? element('span', { class: 'link-tag-name' }, link.tag.name, element('span', { class: `tag-bar ${link.tag.color}` }))
        : null),
    element('span', { class: 'link-last', title: link.isActive ? last.title : endReason(link) },
      link.isActive ? last.text : isPastExpiry(link) ? 'Expired' : 'Used up'),
    element('span', { class: 'link-clicks' }, link.clickCount ? clicks(link.clickCount) : 'No clicks'));
}

function option(label, value) {
  return element('div', {}, element('dt', { class: 'muted' }, label), element('dd', {}, value));
}

function endNotice(link, onReactivate) {
  const reason = endReason(link);
  return element('div', { class: 'notice' },
    icon('alert'),
    element('span', {}, reason[0].toUpperCase() + reason.slice(1)),
    element('button', { type: 'button', class: 'button', 'data-key': 'reactivate', onclick: onReactivate },
      isPastExpiry(link) ? 'Remove date' : 'Remove limit'));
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
  const inGroups = groups.map(group => `/${group.name}`).join(', ');
  const options = [
    link.acceptsExtra ? option('Extra part', `/${link.code}/page`) : null,
    link.clickLimit !== null
      ? option('Clicks left', `${Math.max(0, link.clickLimit - link.clickCount)} of ${link.clickLimit}`)
      : null,
    link.expiresAt !== null ? option('Expires', dateTimeFormat.format(new Date(link.expiresAt))) : null
  ].filter(Boolean);
  const more = iconButton('more', 'More actions', 'more', event => actions.onMore(event.currentTarget));
  more.setAttribute('aria-haspopup', 'menu');
  more.setAttribute('aria-expanded', 'false');

  return [
    element('div', { class: 'detail-head' },
      codeLink(link, true),
      iconButton('pin', isPinned(link) ? 'Unpin' : 'Pin to the top', 'pin', actions.onPin, isPinned(link) ? 'accent' : '')),
    element('p', { class: 'detail-title', title: link.title }, link.title),
    element('p', { class: 'detail-address muted', title: link.targetUrl }, shortUrl(link.targetUrl)),
    link.tag || inGroups
      ? element('div', { class: 'detail-tags' },
        link.tag ? element('span', { class: `detail-tag ${link.tag.color}` }, link.tag.name) : null,
        inGroups ? element('span', { class: 'muted', title: inGroups }, `in ${inGroups}`) : null)
      : null,
    link.isActive ? null : endNotice(link, actions.onReactivate),
    element('div', { class: 'detail-actions' },
      element('a', {
        class: 'box button accent',
        href: `/${link.code}`,
        target: '_blank',
        rel: 'noreferrer',
        'data-key': 'open'
      }, icon('open'), 'Open'),
      iconButton('copy', 'Copy', 'copy', actions.onCopy),
      iconButton('edit', 'Edit', 'edit', actions.onEdit),
      more),
    options.length ? element('dl', { class: 'detail-options' }, ...options) : null,
    usage(link)
  ].filter(Boolean);
}

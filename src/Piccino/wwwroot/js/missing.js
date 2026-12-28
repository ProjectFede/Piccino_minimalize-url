import { element, icon } from './dom.js';
import { endReason, isPastExpiry, shortUrl } from './links.js';
import { linkCount } from './tags.js';

const sameName = (a, b) => a.toLowerCase() === b.toLowerCase();

export function readAddress(pathname) {
  const separator = /\/|%2F|%20/i.exec(pathname.slice(1));
  const code = separator ? pathname.slice(1, separator.index + 1) : pathname.slice(1);
  const extra = separator ? pathname.slice(separator.index + 1 + separator[0].length) : '';
  return { code: decodeURIComponent(code), extra, rest: pathname.slice(code.length + 1) };
}

export function findProblem({ code, extra }, links, groups) {
  const link = links.find(item => sameName(item.code, code));
  const group = groups.find(item => sameName(item.name, code));
  if (link && !link.isActive) {
    const reason = endReason(link);
    return {
      link,
      text: `${reason[0].toUpperCase()}${reason.slice(1)}.`,
      heading: 'This link no longer opens',
      fix: isPastExpiry(link) ? 'expiresAt' : 'clickLimit',
      button: isPastExpiry(link) ? 'Remove date and open' : 'Remove limit and open'
    };
  }
  if (link && extra && !link.acceptsExtra) {
    return {
      link,
      text: `/${link.code} doesn’t accept an extra part.`,
      heading: 'Open pages inside this address?',
      fix: 'acceptsExtra',
      button: 'Accept and open'
    };
  }
  if (link || group) {
    return {
      link,
      group,
      text: link ? 'This extra part can’t be opened.' : `/${group.name} is a group and doesn’t accept an extra part.`,
      heading: link ? 'Open the link without it' : 'Open the group'
    };
  }
  return { text: 'This short name doesn’t exist yet.', canCreate: true };
}

export function suggestedRow({ link, group, button = 'Open', href, onFix }) {
  const name = link?.code ?? group.name;
  return [
    element('span', { class: `code ${link?.tag?.color ?? ''}${link && !link.isActive ? ' ended' : ''}` }, `/${name}`),
    element('div', { class: 'row-text' },
      element('strong', {}, link?.title ?? 'Group'),
      element('span', { class: 'muted' }, link ? shortUrl(link.targetUrl) : linkCount(group.linkIds.length))),
    onFix
      ? element('button', { type: 'button', class: 'box button accent', id: 'missing-open', onclick: onFix }, button)
      : element('a', { class: 'box button accent', id: 'missing-open', href: href ?? `/${name}` }, icon('open'), button)
  ];
}

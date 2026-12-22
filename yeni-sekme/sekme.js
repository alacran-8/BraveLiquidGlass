const $ = id => document.getElementById(id);
if (navigator.language.startsWith('tr')) {
  document.documentElement.lang = 'tr'; document.title = 'Yeni Sekme';
  $('q').placeholder = $('q').ariaLabel = "Web'de ara"; $('siteler').ariaLabel = 'Sık ziyaret edilenler';
}

function zaman() {
  const d = new Date();
  $('saat').textContent = d.toLocaleTimeString(navigator.language, { hour: '2-digit', minute: '2-digit' });
  $('tarih').textContent = d.toLocaleDateString(navigator.language, { day: 'numeric', month: 'long', weekday: 'long' });
  dispatchEvent(new Event('zaman'));
  setTimeout(zaman, 60000 - Date.now() % 60000);
}
zaman();

$('ara').addEventListener('submit', e => {
  e.preventDefault();
  const text = $('q').value.trim();
  if (text) chrome.search.query({ text, disposition: 'CURRENT_TAB' });
});

chrome.topSites.get(siteler => {
  for (const { url, title } of siteler.slice(0, 8)) {
    const a = document.createElement('a'), img = new Image(32, 32), ad = document.createElement('span');
    a.href = url; a.title = title || url; img.alt = '';
    img.src = chrome.runtime.getURL(`/_favicon/?pageUrl=${encodeURIComponent(url)}&size=64`);
    ad.textContent = new URL(url).hostname.replace(/^www\./, '');
    a.append(img, ad); $('siteler').append(a);
  }
  $('siteler').hidden = !siteler.length;
});

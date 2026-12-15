(() => {
  const form = document.getElementById('assistant-form');
  if (!form) return;
  const log = document.getElementById('chat-log'); const input = document.getElementById('message');
  const error = document.getElementById('assistant-error'); const typing = document.getElementById('typing');
  const csrf = form.querySelector('input[name="__RequestVerificationToken"]').value;
  let chatId = sessionStorage.getItem('vet360-ai-chat') || null;
  const inline = (parent, text) => {
    const pattern = /\*\*([^*]+)\*\*|\*([^*]+)\*/g; let index = 0; let match;
    while ((match = pattern.exec(text)) !== null) {
      parent.appendChild(document.createTextNode(text.slice(index, match.index)));
      const element = document.createElement(match[1] ? 'strong' : 'em');
      element.textContent = match[1] || match[2]; parent.appendChild(element); index = pattern.lastIndex;
    }
    parent.appendChild(document.createTextNode(text.slice(index)));
  };
  const format = (node, text) => {
    let list = null;
    text.split(/\r?\n/).forEach(line => {
      const item = line.match(/^\s*[-*]\s+(.+)$/);
      if (item) {
        list ||= document.createElement('ul'); const li = document.createElement('li'); inline(li, item[1]); list.appendChild(li); return;
      }
      if (list) { node.appendChild(list); list = null; }
      const row = document.createElement('div'); inline(row, line); node.appendChild(row);
    });
    if (list) node.appendChild(list);
  };
  const add = (text, who) => { const node = document.createElement('div'); node.className = `message ${who}-message`; format(node, text); log.appendChild(node); log.scrollTop = log.scrollHeight; };
  const call = async (url, body) => {
    const response = await fetch(url, { method: 'POST', headers: { 'Content-Type': 'application/json', RequestVerificationToken: csrf }, body: JSON.stringify(body) });
    const data = response.status === 204 ? {} : await response.json(); if (!response.ok) throw new Error(data.message || 'İşlem tamamlanamadı.'); return data;
  };
  const confirmation = data => {
    const c = data.confirmation; const card = document.createElement('div'); card.className = 'confirmation-card';
    const title = document.createElement('h2'); title.className = 'h6'; title.textContent = 'Randevu onayı'; card.appendChild(title);
    [['Evcil hayvan', c.pet], ['Veteriner', c.veterinarian], ['Hizmet', c.service], ['Tarih', c.date], ['Saat', c.time], ['Süre', `${c.durationMinutes} dk`], ['Ücret', `${c.price} TL`]].forEach(([k,v]) => { const p=document.createElement('p'); p.textContent=`${k}: ${v}`; card.appendChild(p); });
    const ok=document.createElement('button'); ok.className='btn btn-success btn-sm me-2'; ok.textContent='Randevuyu Onayla';
    const cancel=document.createElement('button'); cancel.className='btn btn-outline-secondary btn-sm'; cancel.textContent='Vazgeç';
    ok.onclick=async()=>{ ok.disabled=cancel.disabled=true; try { const r=await call('/Assistant/Confirm',{chatId,confirmationId:c.confirmationId}); add(r.message,'assistant'); card.remove(); } catch(e){ error.textContent=e.message; error.classList.remove('d-none'); } };
    cancel.onclick=()=>{ card.remove(); add('Randevu isteği iptal edildi.','assistant'); }; card.append(ok,cancel); log.appendChild(card); log.scrollTop=log.scrollHeight;
  };
  const send = async text => { error.classList.add('d-none'); add(text,'user'); input.value=''; typing.classList.remove('d-none'); try { const data=await call('/Assistant/Message',{message:text,chatId}); chatId=data.chatId; sessionStorage.setItem('vet360-ai-chat',chatId); add(data.message,'assistant'); if(data.confirmation) confirmation(data); } catch(e){ error.textContent=e.message; error.classList.remove('d-none'); } finally { typing.classList.add('d-none'); } };
  form.addEventListener('submit', e => { e.preventDefault(); const text=input.value.trim(); if(text) send(text); });
  document.querySelectorAll('.quick-prompt').forEach(b => b.onclick=()=>send(b.textContent));
  document.getElementById('new-chat').onclick=async()=>{ if(chatId) await call('/Assistant/Reset',{chatId}); chatId=null; sessionStorage.removeItem('vet360-ai-chat'); log.replaceChildren(); add('Yeni sohbet başladı. Size nasıl yardımcı olabilirim?','assistant'); };
})();

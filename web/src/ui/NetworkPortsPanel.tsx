import { useCallback, useEffect, useState } from 'react';
import { Cable, Plus, Save, Trash2 } from 'lucide-react';

type Api = (path: string, init?: RequestInit) => Promise<Response>;
type Vlan = { id: string; vlanNumber: number; name: string; description: string | null };
type PortVlan = { id: string; vlanNumber: number; name: string; vlanMode: 'Tagged' | 'Untagged' };
type PortConnection = { id: string; cableType: string; status: string; remoteDeviceName: string; remotePortNumber: number; remotePortName: string | null };
type Port = { id: string; portNumber: number; portName: string; portType: string; isActive: boolean; description: string; vlans: PortVlan[]; connections: PortConnection[] };

type Props = { deviceId: string; canEdit: boolean; rtl: boolean; api: Api };
const portTypes = ['RJ45', 'SFP', 'SFP+', 'FiberOptic', 'Other'];
const newId = () => globalThis.crypto?.randomUUID?.() ?? 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, c => { const r = Math.random() * 16 | 0; return (c === 'x' ? r : (r & 3 | 8)).toString(16); });

export function NetworkPortsPanel({ deviceId, canEdit, rtl, api }: Props) {
  const [ports, setPorts] = useState<Port[]>([]);
  const [vlans, setVlans] = useState<Vlan[]>([]);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [bulkCount, setBulkCount] = useState('48');
  const [dirty, setDirty] = useState(false);
  const txt = (en: string, fa: string) => rtl ? fa : en;

  const load = useCallback(async () => {
    setLoading(true); setError('');
    try {
      const response = await api(`/api/network-devices/${deviceId}`);
      const data = await response.json() as { ports: Port[]; vlans: Vlan[] };
      setPorts(data.ports.map(port => ({ ...port, portName: port.portName ?? '', description: port.description ?? '' })));
      setVlans(data.vlans.map(vlan => ({ ...vlan, description: vlan.description ?? '' })));
      setDirty(false);
    } catch (reason) { setError(reason instanceof Error ? reason.message : txt('Could not load ports.', 'بارگذاری پورت‌ها انجام نشد.')); }
    finally { setLoading(false); }
  }, [api, deviceId]);

  useEffect(() => { void load(); }, [load]);

  const patchPort = (id: string, patch: Partial<Port>) => { setPorts(current => current.map(port => port.id === id ? { ...port, ...patch } : port)); setDirty(true); };
  const addPorts = (count: number) => {
    const quantity = Math.min(1024, Math.max(0, count - ports.length));
    const used = new Set(ports.map(port => port.portNumber));
    const additions: Port[] = [];
    let number = 1;
    while (additions.length < quantity && number <= 1024) {
      if (!used.has(number)) { used.add(number); additions.push({ id: newId(), portNumber: number, portName: '', portType: 'RJ45', isActive: true, description: '', vlans: [], connections: [] }); }
      number++;
    }
    setPorts(current => [...current, ...additions].sort((a,b) => a.portNumber-b.portNumber)); setDirty(true);
  };
  const addVlan = () => {
    const used = new Set(vlans.map(vlan => vlan.vlanNumber));
    let number = 1; while (used.has(number) && number <= 4094) number++;
    if (number > 4094) { setError(txt('No VLAN numbers are available.', 'شمارهٔ آزاد برای VLAN وجود ندارد.')); return; }
    setVlans(current => [...current, { id: newId(), vlanNumber: number, name: `VLAN ${number}`, description: '' }].sort((a,b) => a.vlanNumber-b.vlanNumber)); setDirty(true);
  };
  const updateVlan = (id: string, patch: Partial<Vlan>) => { setVlans(current => current.map(vlan => vlan.id === id ? { ...vlan, ...patch } : vlan)); setDirty(true); };
  const removeVlan = (id: string) => {
    setVlans(current => current.filter(vlan => vlan.id !== id));
    setPorts(current => current.map(port => ({ ...port, vlans: port.vlans.filter(vlan => vlan.id !== id) })));
    setDirty(true);
  };
  const assignVlan = (port: Port, vlanId: string, checked: boolean) => {
    const currentIds = port.vlans.map(vlan => vlan.id);
    const nextIds = checked ? [...currentIds, vlanId] : currentIds.filter(id => id !== vlanId);
    const nextVlans = nextIds.map(id => {
      const existing = port.vlans.find(vlan => vlan.id === id);
      const definition = vlans.find(vlan => vlan.id === id)!;
      return { id, vlanNumber: definition.vlanNumber, name: definition.name, vlanMode: existing?.vlanMode ?? (port.vlans.some(vlan => vlan.vlanMode === 'Untagged') ? 'Tagged' : 'Untagged') } as PortVlan;
    });
    patchPort(port.id, { vlans: nextVlans });
  };
  const setVlanMode = (port: Port, vlanId: string, mode: 'Tagged' | 'Untagged') => {
    const next = port.vlans.map(vlan => ({ ...vlan, vlanMode: vlan.id === vlanId ? mode : mode === 'Untagged' && vlan.vlanMode === 'Untagged' ? 'Tagged' as const : vlan.vlanMode }));
    patchPort(port.id, { vlans: next });
  };

  const save = async () => {
    setSaving(true); setError(''); setNotice('');
    try {
      const response = await api(`/api/network-devices/${deviceId}`, { method: 'PUT', body: JSON.stringify({
        vlans: vlans.map(({ id, vlanNumber, name, description }) => ({ id, vlanNumber, name, description: description || null })),
        ports: ports.map(port => ({ id: port.id, portNumber: port.portNumber, portName: port.portName || null, portType: port.portType, isActive: port.isActive, description: port.description || null, vlanIds: port.vlans.map(vlan => vlan.id), taggedVlanIds: port.vlans.filter(vlan => vlan.vlanMode === 'Tagged').map(vlan => vlan.id) }))
      }) });
      const result = await response.json() as { preservedConnectedPortCount?: number; adjustedPortNumberCount?: number };
      const preserved = result.preservedConnectedPortCount ?? 0;
      const adjusted = result.adjustedPortNumberCount ?? 0;
      setNotice(`${txt('Port and VLAN configuration saved.', 'پورت‌ها و VLANها ذخیره شدند.')}${preserved ? txt(` Kept ${preserved} cable-connected port(s).`, ` ${preserved} پورتِ متصل به کابل نگه داشته شد.`) : ''}${adjusted ? txt(` Adjusted ${adjusted} conflicting port number(s).`, ` شمارهٔ ${adjusted} پورت برای جلوگیری از تداخل تغییر کرد.`) : ''}`);
      await load();
    } catch (reason) { setError(reason instanceof Error ? reason.message : txt('Could not save ports.', 'ذخیرهٔ پورت‌ها انجام نشد.')); }
    finally { setSaving(false); }
  };

  return <section className="network-device-panel">
    <div className="network-device-heading"><div><h3><Cable size={17}/>{txt('Interfaces and VLANs', 'رابط‌ها و VLANها')}</h3><p>{txt('Manage ports, VLAN membership, and per-port notes for this device.', 'پورت‌ها، عضویت VLAN و توضیح مستقل هر پورت را مدیریت کنید.')}</p></div>{canEdit&&<button className="primary" disabled={saving||loading||!dirty} onClick={()=>void save()}><Save size={15}/>{saving?txt('Saving…','در حال ذخیره…'):txt('Save network settings','ذخیرهٔ تنظیمات شبکه')}</button>}</div>
    {error&&<div className="error-banner">{error}<button onClick={()=>setError('')}>×</button></div>}{notice&&<div className="notice-banner">{notice}<button onClick={()=>setNotice('')}>×</button></div>}
    {loading?<div className="empty-state">{txt('Loading interfaces…','در حال بارگذاری رابط‌ها…')}</div>:<>
      <div className="network-subsection"><div className="network-subsection-heading"><div><b>{txt('VLANs','VLANها')}</b><span>{txt(' VLANs are device-specific; a port can use one untagged and several tagged VLANs.', ' هر VLAN مختص همین تجهیز است؛ هر پورت می‌تواند یک VLAN بدون برچسب و چند VLAN برچسب‌دار داشته باشد.')}</span></div>{canEdit&&<button className="ghost" onClick={addVlan}><Plus size={14}/>{txt('Add VLAN','افزودن VLAN')}</button>}</div>
        {vlans.length===0?<div className="network-empty">{txt('No VLANs defined for this device.', 'برای این تجهیز VLAN تعریف نشده است.')}</div>:<div className="network-vlan-list">{vlans.map(vlan=><div className="network-vlan-row" key={vlan.id}><label>{txt('VLAN number','شماره VLAN')}<input type="number" min="1" max="4094" value={vlan.vlanNumber} disabled={!canEdit} onChange={event=>updateVlan(vlan.id,{vlanNumber:Number(event.target.value)})}/></label><label>{txt('VLAN name','نام VLAN')}<input maxLength={100} value={vlan.name} readOnly={!canEdit} onChange={event=>updateVlan(vlan.id,{name:event.target.value})}/></label><label className="vlan-description">{txt('Description','توضیحات')}<input maxLength={500} value={vlan.description??''} readOnly={!canEdit} onChange={event=>updateVlan(vlan.id,{description:event.target.value})}/></label>{canEdit&&<button className="icon-btn danger-action" title={txt('Delete VLAN','حذف VLAN')} onClick={()=>removeVlan(vlan.id)}><Trash2 size={14}/></button>}</div>)}</div>}
      </div>
      <div className="network-subsection"><div className="network-subsection-heading"><div><b>{txt('Ports','پورت‌ها')}</b><span>{txt(` ${ports.length} configured`, ` ${ports.length} پورت`)}</span></div>{canEdit&&<div className="network-port-actions"><label>{txt('Total ports','تعداد کل پورت‌ها')}<input type="number" min="1" max="1024" value={bulkCount} onChange={event=>setBulkCount(event.target.value)}/></label><button className="ghost" onClick={()=>addPorts(Number(bulkCount)||1)}><Plus size={14}/>{txt('Set total','تنظیم تعداد')}</button><button className="ghost" onClick={()=>addPorts(ports.length+1)}><Plus size={14}/>{txt('Add one','افزودن یک پورت')}</button></div>}</div>
        {ports.length===0?<div className="network-empty">{txt('No ports are defined. Use Add ports to create a port range, such as 48 switch ports.', 'پورتی تعریف نشده است. برای ساخت بازه‌ای مثل ۴۸ پورت سوئیچ، «افزودن پورت» را بزنید.')}</div>:<div className="network-ports-table-wrap"><table className="network-ports-table"><thead><tr><th>{txt('Port #','شماره')}</th><th>{txt('Name / type','نام / نوع')}</th><th>{txt('State','وضعیت')}</th><th>{txt('VLAN membership','عضویت VLAN')}</th><th>{txt('Connections','اتصال‌ها')}</th><th>{txt('Description','توضیح پورت')}</th>{canEdit&&<th>{txt('Actions','عملیات')}</th>}</tr></thead><tbody>{ports.map(port=><tr key={port.id}><td><input className="port-number-input" type="number" min="1" max="1024" value={port.portNumber} readOnly={!canEdit} onChange={event=>patchPort(port.id,{portNumber:Number(event.target.value)})}/></td><td><input className="port-name-input" maxLength={80} placeholder={txt('Port name','نام پورت')} value={port.portName} readOnly={!canEdit} onChange={event=>patchPort(port.id,{portName:event.target.value})}/><select value={port.portType} disabled={!canEdit} onChange={event=>patchPort(port.id,{portType:event.target.value})}>{portTypes.map(type=><option key={type}>{type}</option>)}</select></td><td><label className="port-active"><input type="checkbox" checked={port.isActive} disabled={!canEdit} onChange={event=>patchPort(port.id,{isActive:event.target.checked})}/>{port.isActive?txt('Enabled','فعال'):txt('Disabled','غیرفعال')}</label></td><td><details className="port-vlan-picker"><summary>{port.vlans.length?port.vlans.map(vlan=>vlan.vlanNumber).join(', '):txt('Assign VLANs','انتخاب VLAN')}</summary><div>{vlans.map(vlan=>{const assigned=port.vlans.find(item=>item.id===vlan.id);return <label className="port-vlan-option" key={vlan.id}><input type="checkbox" checked={Boolean(assigned)} disabled={!canEdit} onChange={event=>assignVlan(port,vlan.id,event.target.checked)}/><span>{vlan.vlanNumber} · {vlan.name}</span>{assigned&&<select value={assigned.vlanMode} disabled={!canEdit} onChange={event=>setVlanMode(port,vlan.id,event.target.value as 'Tagged'|'Untagged')}><option value="Untagged">Untagged</option><option value="Tagged">Tagged</option></select>}</label>;})}</div></details></td><td>{port.connections.length?port.connections.map(connection=><span className="port-connection" key={connection.id}>{connection.remoteDeviceName} · {connection.remotePortName||`#${connection.remotePortNumber}`} ({connection.status})</span>):<span className="network-muted">—</span>}</td><td><textarea rows={2} maxLength={500} placeholder={txt('Purpose, VLAN role, patch panel…','کاربرد، نقش VLAN، پچ‌پنل…')} value={port.description} readOnly={!canEdit} onChange={event=>patchPort(port.id,{description:event.target.value})}/></td>{canEdit&&<td><button className="icon-btn danger-action" title={txt('Remove port','حذف پورت')} disabled={port.connections.length>0} onClick={()=>{setPorts(current=>current.filter(item=>item.id!==port.id));setDirty(true);}}><Trash2 size={14}/></button></td>}</tr>)}</tbody></table></div>}
      </div>
    </>}
  </section>;
}

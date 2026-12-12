import { useEffect, useMemo, useState } from 'react'
import { App as AntApp, Avatar, Badge, Button, Card, Col, ConfigProvider, Dropdown, Form, Input, Layout, Menu, Progress, Row, Space, Statistic, Table, Tag, Tooltip, Typography } from 'antd'
import { AppstoreOutlined, AuditOutlined, BarChartOutlined, BellOutlined, BoxPlotOutlined, CreditCardOutlined, DashboardOutlined, DatabaseOutlined, DownOutlined, FileProtectOutlined, FileTextOutlined, InboxOutlined, LogoutOutlined, MenuFoldOutlined, MenuUnfoldOutlined, RobotOutlined, SearchOutlined, SettingOutlined, TruckOutlined, UserOutlined, WalletOutlined } from '@ant-design/icons'
import axios from 'axios'
import type { ColumnsType } from 'antd/es/table'
import MasterDataPage from './modules/master-data/MasterDataPage'
import InboundPage from './modules/inbound/InboundPage'
import CargoTraceabilityPanel from './modules/inbound/CargoTraceabilityPanel'
import InventoryPage from './modules/inventory/InventoryPage'
import InspectionPage from './modules/inspection/InspectionPage'
import OutboundPage from './modules/outbound/OutboundPage'
import DocumentsPage from './modules/documents/DocumentsPage'
import BillingPage from './modules/billing/BillingPage'
import AIPage from './modules/ai/AIPage'
import IdentityAdminPage from './modules/identity/IdentityAdminPage'
import ReportsPage from './modules/reports/ReportsPage'
import './App.css'

const API = import.meta.env.VITE_API_URL ?? 'http://localhost:5298/api'
type UserSession = { userId: string; username: string; email: string; fullName: string; accessToken: string; expiresAt: string }
type RowData = { id: string; code?: string; name?: string; status?: string; quantity?: number; location?: string; [key: string]: unknown }

const menuItems = [
  { type: 'group' as const, label: 'KHÔNG GIAN LÀM VIỆC', children: [
    { key: 'dashboard', icon: <DashboardOutlined />, label: 'Tổng quan' },
  ] },
  { type: 'group' as const, label: 'VẬN HÀNH KHO', children: [
    { key: 'master', icon: <DatabaseOutlined />, label: 'Danh mục kho' },
    { key: 'inbound', icon: <InboxOutlined />, label: 'Nhập kho' },
    { key: 'traceability', icon: <SearchOutlined />, label: 'Truy vết hàng hóa' },
    { key: 'inventory', icon: <AppstoreOutlined />, label: 'Tồn kho & kiểm kê' },
    { key: 'inspection', icon: <AuditOutlined />, label: 'Kiểm tra hàng' },
    { key: 'outbound', icon: <TruckOutlined />, label: 'Xuất kho & bàn giao' },
  ] },
  { type: 'group' as const, label: 'HỒ SƠ & PHÂN TÍCH', children: [
    { key: 'documents', icon: <FileTextOutlined />, label: 'Chứng từ & OCR' },
    { key: 'billing', icon: <WalletOutlined />, label: 'Tài chính' },
    { key: 'ai', icon: <RobotOutlined />, label: 'AI & cảnh báo' },
    { key: 'reports', icon: <BarChartOutlined />, label: 'Báo cáo' },
  ] },
  { type: 'group' as const, label: 'HỆ THỐNG', children: [
    { key: 'settings', icon: <SettingOutlined />, label: 'Quản trị & phân quyền' },
  ] },
]
const flatMenuItems = menuItems.flatMap(group => group.children)
const endpointMap: Record<string, string> = {
  master: '/master-data/warehouses', inbound: '/inbound/shipments', inventory: '/inventory/balances',
  inspection: '/inspection/cargo-inspections', outbound: '/outbound/orders', documents: '/documents',
  billing: '/billing/invoices', ai: '/ai/requests', reports: '/audit/logs', settings: '/identity/users',
}
const titleMap: Record<string, string> = Object.fromEntries(flatMenuItems.map(x => [x.key, x.label]))

function Login({ onLogin }: { onLogin: (session: UserSession) => void }) {
  const { message } = AntApp.useApp()
  const [loading, setLoading] = useState(false)
  const [form] = Form.useForm()
  const submit = async (values: { usernameOrEmail: string; password: string }) => {
    setLoading(true)
    try {
      const { data } = await axios.post<UserSession>(`${API}/auth/login`, values)
      localStorage.setItem('uiscfs.session', JSON.stringify(data))
      onLogin(data)
    } catch (error) {
      const detail = axios.isAxiosError(error) ? (error.response?.data as { message?: string } | undefined)?.message : undefined
      message.error(detail ?? 'Không thể đăng nhập. Hãy kiểm tra API và thông tin tài khoản.')
    } finally { setLoading(false) }
  }
  return <div className="login-page"><Card className="login-card" bordered={false}>
    <div className="brand-mark">UI</div><Typography.Title level={2}>U&I Smart CFS</Typography.Title>
    <Typography.Paragraph type="secondary">Hệ thống quản lý kho CFS thông minh</Typography.Paragraph>
    <Form form={form} layout="vertical" onFinish={submit} requiredMark={false}>
      <Form.Item name="usernameOrEmail" label="Tên đăng nhập hoặc email" rules={[{ required: true, message: 'Nhập tài khoản' }]}><Input size="large" prefix={<UserOutlined />} placeholder="username hoặc email" /></Form.Item>
      <Form.Item name="password" label="Mật khẩu" rules={[{ required: true, message: 'Nhập mật khẩu' }]}><Input.Password size="large" placeholder="Mật khẩu" /></Form.Item>
      <Button type="primary" htmlType="submit" size="large" block loading={loading}>Đăng nhập</Button>
    </Form>
    <Typography.Text type="secondary" className="login-foot">Đăng nhập bằng tài khoản đã được quản trị viên cấp.</Typography.Text>
  </Card></div>
}

function Dashboard({ session, onLogout }: { session: UserSession; onLogout: () => void }) {
  const [selected, setSelected] = useState('dashboard')
  const [collapsed, setCollapsed] = useState(false)
  const [rows, setRows] = useState<RowData[]>([])
  const [loading, setLoading] = useState(false)
  const [loaded, setLoaded] = useState(false)
  const { message } = AntApp.useApp()
  const client = useMemo(() => axios.create({ baseURL: API, headers: { Authorization: `Bearer ${session.accessToken}` } }), [session.accessToken])
  useEffect(() => { const interceptor = client.interceptors.response.use(response => response, error => { if (axios.isAxiosError(error) && error.response?.status === 401) onLogout(); return Promise.reject(error) }); return () => { client.interceptors.response.eject(interceptor) } }, [client, onLogout])

  const loadModule = async (key: string) => {
    setSelected(key); setRows([]); setLoaded(false)
    const endpoint = endpointMap[key]
    if (!endpoint) return
    setLoading(true)
    try {
      const { data } = await client.get(endpoint)
      setRows(Array.isArray(data) ? data : [])
      setLoaded(true)
    } catch (error) {
      const detail = axios.isAxiosError(error) ? (error.response?.data as { message?: string } | undefined)?.message : undefined
      message.error(detail ?? `Không tải được dữ liệu ${titleMap[key]}`)
    } finally { setLoading(false) }
  }

  const columns: ColumnsType<RowData> = [
    { title: 'Mã', dataIndex: 'code', key: 'code', render: (_, r) => String(r.code ?? r.customerCode ?? r.shipmentCode ?? r.orderCode ?? r.documentCode ?? r.invoiceNumber ?? r.cargoCode ?? r.id).slice(0, 32) },
    { title: 'Tên / Mô tả', dataIndex: 'name', key: 'name', render: (_, r) => String(r.name ?? r.companyName ?? r.description ?? r.cargoName ?? r.documentName ?? r.customerName ?? '—') },
    { title: 'Trạng thái', dataIndex: 'status', key: 'status', render: v => v ? <Tag color={String(v).toLowerCase().includes('active') || String(v).toLowerCase().includes('available') ? 'green' : 'blue'}>{String(v)}</Tag> : '—' },
    { title: 'Số lượng', dataIndex: 'quantityOnHand', key: 'quantity', render: (_, r) => String(r.quantityOnHand ?? r.quantity ?? r.totalAmount ?? '—') },
  ]

  return <Layout className="app-shell">
    <Layout.Sider trigger={null} collapsible collapsed={collapsed} collapsedWidth={78} width={264} className="sidebar">
      <div className="side-brand"><div className="brand-mark">UI</div>{!collapsed && <div className="brand-copy"><b>U&I Smart CFS</b><small>SMART CFS PLATFORM</small></div>}</div><div className="side-caption">{!collapsed && <span>MENU CHÍNH</span>}</div>
      <Menu theme="dark" mode="inline" selectedKeys={[selected]} items={menuItems} onClick={({ key }) => void loadModule(key)} />
      <div className="side-bottom">{!collapsed && <><div className="sidebar-status"><span className="status-dot" /> Hệ thống sẵn sàng</div><small>SMART CFS · v1.0</small></>}</div>
    </Layout.Sider>
    <Layout>
      <Layout.Header className="topbar">
        <div className="topbar-left">
          <Tooltip title={collapsed ? 'Mở rộng menu' : 'Thu gọn menu'}>
            <Button className="header-icon-button" type="text" shape="circle" icon={collapsed ? <MenuUnfoldOutlined /> : <MenuFoldOutlined />} onClick={() => setCollapsed(!collapsed)} />
          </Tooltip>
          <div className="page-heading"><span>WORKSPACE / SMART CFS</span><Typography.Text strong>{titleMap[selected]}</Typography.Text></div>
        </div>
        <Input.Search className="global-search" placeholder="Tìm nhanh phân hệ..." allowClear onSearch={value => {
          const query = value.trim().toLocaleLowerCase('vi')
          const match = flatMenuItems.find(item => item.label.toLocaleLowerCase('vi').includes(query))
          if (match) void loadModule(match.key)
        }} />
        <div className="topbar-actions">
          <Tooltip title="Thông báo"><Badge dot offset={[-3, 3]}><Button className="header-icon-button" type="text" shape="circle" icon={<BellOutlined />} /></Badge></Tooltip>
          <Dropdown placement="bottomRight" menu={{ items: [
            { key: 'account', label: session.fullName || session.username, disabled: true },
            { type: 'divider' },
            { key: 'logout', label: 'Đăng xuất', icon: <LogoutOutlined />, danger: true },
          ], onClick: ({ key }) => { if (key === 'logout') onLogout() } }}>
            <Button className="user-trigger" type="text">
              <Avatar size={34} icon={<UserOutlined />} />
              <span className="user-name">{session.fullName || session.username}</span>
              <DownOutlined className="user-chevron" />
            </Button>
          </Dropdown>
        </div>
      </Layout.Header>
      <Layout.Content className="content">
        {selected === 'master' ? <MasterDataPage client={client} /> : selected === 'inbound' ? <InboundPage client={client} /> : selected === 'traceability' ? <CargoTraceabilityPanel client={client} /> : selected === 'inventory' ? <InventoryPage client={client} /> : selected === 'inspection' ? <InspectionPage client={client} /> : selected === 'outbound' ? <OutboundPage client={client} /> : selected === 'documents' ? <DocumentsPage client={client} /> : selected === 'billing' ? <BillingPage client={client} /> : selected === 'ai' ? <AIPage client={client} /> : selected === 'settings' ? <IdentityAdminPage client={client} /> : selected === 'reports' ? <ReportsPage client={client} /> : selected === 'dashboard' ? <>
          <div className="welcome"><div><Typography.Title level={2}>Xin chào, {session.fullName || session.username}</Typography.Title><Typography.Text type="secondary">Trung tâm vận hành kho CFS · Theo dõi và điều phối nghiệp vụ</Typography.Text></div><Button type="primary" icon={<SearchOutlined />} onClick={() => void loadModule('inventory')}>Tra cứu tồn kho</Button></div>
          <Row gutter={[16,16]}>
            <Col xs={24} sm={12} xl={6}><Card><Statistic title="Phân hệ có màn hình nghiệp vụ riêng" value={10} suffix="/ 10" /></Card></Col>
            <Col xs={24} sm={12} xl={6}><Card><Statistic title="Tình trạng kết nối" value="API" valueStyle={{ color: '#16a34a' }} /></Card></Col>
            <Col xs={24} sm={12} xl={6}><Card><Statistic title="Nền tảng" value=".NET 10" /></Card></Col>
            <Col xs={24} sm={12} xl={6}><Card><Statistic title="Cơ sở dữ liệu" value="MySQL" /></Card></Col>
          </Row>
          <Card title="Tiến độ dự án" className="section-card">
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'baseline', gap: 12, flexWrap: 'wrap' }}>
              <div><Typography.Title level={2} style={{ margin: 0 }}>57%</Typography.Title><Typography.Text type="secondary">Ước tính hoàn thành theo phạm vi chức năng đã có mã nguồn</Typography.Text></div>
              <Tag color="processing">Đang phát triển</Tag>
            </div>
            <Progress percent={57} status="active" strokeWidth={12} />
            <Row gutter={[12, 12]} style={{ marginTop: 12 }}>
              <Col xs={24} md={8}><div className="info-tile"><b>Đã có nền tảng</b><span>Đăng nhập, cấu trúc backend, dữ liệu nghiệp vụ và kết nối API nền tảng.</span></div></Col>
              <Col xs={24} md={8}><div className="info-tile"><b>Đang ưu tiên</b><span>Danh mục kho, nhập kho, tồn kho, điều chuyển, kiểm kê và xuất kho.</span></div></Col>
              <Col xs={24} md={8}><div className="info-tile"><b>Còn phải làm</b><span>Hoàn thiện giao diện các phân hệ, kiểm thử tích hợp, bảo mật và triển khai.</span></div></Col>
            </Row>
            <Typography.Paragraph type="secondary" style={{ marginTop: 12, marginBottom: 0 }}>
              Đây là mức ước tính tiến độ mã nguồn, chưa phải tỷ lệ nghiệm thu. CI gần nhất đã build thành công frontend và backend; kiểm thử tích hợp, phân quyền, dữ liệu MySQL và luồng nghiệp vụ đầu-cuối vẫn chưa được xác nhận.
            </Typography.Paragraph>
          </Card>
          <Card title="Truy cập nhanh" className="section-card"><Row gutter={[12,12]}>{flatMenuItems.filter(x => x.key !== 'dashboard').map(item => <Col xs={12} md={8} xl={6} key={item.key}><Button block size="large" className="quick-link" icon={item.icon} onClick={() => void loadModule(item.key)}>{item.label}</Button></Col>)}</Row></Card>
          <Card title="Kiến trúc hệ thống" className="section-card"><Row gutter={[16,16]}><Col xs={24} md={8}><div className="info-tile"><b>Frontend</b><span>React · TypeScript · Ant Design</span></div></Col><Col xs={24} md={8}><div className="info-tile"><b>Backend</b><span>ASP.NET Core Web API · Modular Monolith</span></div></Col><Col xs={24} md={8}><div className="info-tile"><b>Database</b><span>MySQL 8 · Entity Framework Core</span></div></Col></Row></Card>
        </> : <Card className="section-card" title={titleMap[selected]} extra={endpointMap[selected] ? <Button icon={<SearchOutlined />} onClick={() => void loadModule(selected)}>Tải lại</Button> : null}>
          {endpointMap[selected] ? <Table rowKey="id" columns={columns} dataSource={rows} loading={loading} pagination={{ pageSize: 10, showSizeChanger: true }} locale={{ emptyText: loaded ? 'Chưa có dữ liệu' : 'Nhấn tải lại để lấy dữ liệu' }} scroll={{ x: 700 }} /> : <Typography.Paragraph type="secondary">Phân hệ này đang được hoàn thiện giao diện và kết nối nghiệp vụ.</Typography.Paragraph>}
        </Card>}
        <div className="footer-note">U&I Smart CFS · Intelligent Container Freight Station Management System</div>
      </Layout.Content>
    </Layout>
  </Layout>
}

export default function App() {
  const [session, setSession] = useState<UserSession | null>(() => {
    try { const raw = localStorage.getItem('uiscfs.session'); if (!raw) return null; const parsed = JSON.parse(raw) as UserSession; if (!parsed.accessToken || !parsed.expiresAt || new Date(parsed.expiresAt).getTime() <= Date.now()) { localStorage.removeItem('uiscfs.session'); return null } return parsed } catch { localStorage.removeItem('uiscfs.session'); return null }
  })
  const logout = () => { localStorage.removeItem('uiscfs.session'); setSession(null) }
  return <ConfigProvider theme={{ token: { colorPrimary: '#1677ff', borderRadius: 10, fontFamily: 'Inter, Segoe UI, sans-serif' } }}>
    <AntApp>{session ? <Dashboard session={session} onLogout={logout} /> : <Login onLogin={setSession} />}</AntApp>
  </ConfigProvider>
}

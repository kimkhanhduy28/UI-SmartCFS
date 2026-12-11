import { useCallback, useEffect, useMemo, useState } from 'react'
import { App, Button, Card, Col, DatePicker, Form, Input, InputNumber, Modal, Popconfirm, Row, Select, Space, Table, Tabs, Tag, Typography } from 'antd'
import { CheckOutlined, CloseCircleOutlined, PlusOutlined, ReloadOutlined, SearchOutlined } from '@ant-design/icons'
import axios, { type AxiosInstance } from 'axios'
import type { ColumnsType } from 'antd/es/table'
import dayjs from 'dayjs'

type RowData = { id: string; [key: string]: unknown }
type MovementValues = { cargoId: string; movementType: 'IN' | 'OUT' | 'TRANSFER'; fromLocationId?: string; toLocationId?: string; quantity: number; referenceCode?: string; notes?: string }
type CountLine = { cargoId: string; locationId: string; actualQuantity: number; notes?: string }
type CountValues = { countCode: string; warehouseId: string; locationId?: string; countDate: dayjs.Dayjs; notes?: string; lines: CountLine[] }

const errorMessage = (error: unknown, fallback: string) =>
  axios.isAxiosError(error) ? String((error.response?.data as { message?: string } | undefined)?.message ?? fallback) : fallback

export default function InventoryPage({ client }: { client: AxiosInstance }) {
  const { message } = App.useApp()
  const [tab, setTab] = useState('balances')
  const [balances, setBalances] = useState<RowData[]>([])
  const [movements, setMovements] = useState<RowData[]>([])
  const [counts, setCounts] = useState<RowData[]>([])
  const [summary, setSummary] = useState<RowData | null>(null)
  const [cargo, setCargo] = useState<RowData[]>([])
  const [locations, setLocations] = useState<RowData[]>([])
  const [warehouses, setWarehouses] = useState<RowData[]>([])
  const [loading, setLoading] = useState(false)
  const [movementOpen, setMovementOpen] = useState(false)
  const [countOpen, setCountOpen] = useState(false)
  const [query, setQuery] = useState('')
  const [movementTypeFilter, setMovementTypeFilter] = useState<string>()
  const [movementLocationFilter, setMovementLocationFilter] = useState<string>()
  const [movementReferenceFilter, setMovementReferenceFilter] = useState('')
  const [movementFrom, setMovementFrom] = useState<dayjs.Dayjs | null>(null)
  const [movementTo, setMovementTo] = useState<dayjs.Dayjs | null>(null)
  const [movementForm] = Form.useForm<MovementValues>()
  const [countForm] = Form.useForm<CountValues>()
  const movementType = Form.useWatch('movementType', movementForm)
  const countWarehouseId = Form.useWatch('warehouseId', countForm)

  const load = useCallback(async () => {
    setLoading(true)
    try {
      const [b, m, c, l, w, ic, report] = await Promise.all([
        client.get('/inventory/balances'),
        client.get('/inventory/movements'),
        client.get('/inbound/cargo'),
        client.get('/master-data/locations'),
        client.get('/master-data/warehouses'),
        client.get('/inventory/counts'),
        client.get('/inventory/summary'),
      ])
      setBalances(Array.isArray(b.data) ? b.data : [])
      setMovements(Array.isArray(m.data) ? m.data : [])
      setCargo(Array.isArray(c.data) ? c.data : [])
      setLocations(Array.isArray(l.data) ? l.data : [])
      setWarehouses(Array.isArray(w.data) ? w.data : [])
      setCounts(Array.isArray(ic.data) ? ic.data : [])
      setSummary(report.data && typeof report.data === 'object' ? report.data as RowData : null)
    } catch (error) {
      message.error(errorMessage(error, 'Không tải được dữ liệu quản lý kho'))
    } finally {
      setLoading(false)
    }
  }, [client, message])

  useEffect(() => { void load() }, [load])

  const locationOptions = useMemo(() => locations.filter(x => x.isActive !== false).map(x => ({
    label: [x.warehouseCode, x.zoneCode, x.locationCode].filter(Boolean).join(' / ') || String(x.id),
    value: String(x.id),
  })), [locations])
  const cargoOptions = useMemo(() => cargo.map(x => ({
    label: String(x.cargoCode) + ' – ' + String(x.cargoName),
    value: String(x.id),
  })), [cargo])
  const warehouseOptions = useMemo(() => warehouses.filter(x => x.isActive !== false).map(x => ({
    label: String(x.warehouseCode) + ' – ' + String(x.warehouseName),
    value: String(x.id),
  })), [warehouses])
  const countLocationOptions = useMemo(() => {
    const selectedWarehouse = warehouses.find(x => String(x.id) === String(countWarehouseId))
    return locations
      .filter(x => x.isActive !== false && (!selectedWarehouse || x.warehouseCode === selectedWarehouse.warehouseCode))
      .map(x => ({ label: [x.warehouseCode, x.zoneCode, x.locationCode].filter(Boolean).join(' / ') || String(x.id), value: String(x.id) }))
  }, [countWarehouseId, locations, warehouses])

  const searchMovements = async () => {
    try {
      const response = await client.get('/inventory/movements', {
        params: {
          movementType: movementTypeFilter || undefined,
          locationId: movementLocationFilter || undefined,
          referenceCode: movementReferenceFilter.trim() || undefined,
          from: movementFrom?.toISOString(),
          to: movementTo?.toISOString(),
        },
      })
      setMovements(Array.isArray(response.data) ? response.data : [])
    } catch (error) {
      message.error(errorMessage(error, 'Không thể lọc lịch sử giao dịch'))
    }
  }

  const resetMovementFilters = async () => {
    setMovementTypeFilter(undefined)
    setMovementLocationFilter(undefined)
    setMovementReferenceFilter('')
    setMovementFrom(null)
    setMovementTo(null)
    try {
      const response = await client.get('/inventory/movements')
      setMovements(Array.isArray(response.data) ? response.data : [])
    } catch (error) {
      message.error(errorMessage(error, 'Không thể tải lịch sử giao dịch'))
    }
  }

  const submitMovement = async () => {
    try {
      const values = await movementForm.validateFields()
      const payload = {
        ...values,
        fromLocationId: values.movementType === 'IN' ? null : values.fromLocationId,
        toLocationId: values.movementType === 'OUT' ? null : values.toLocationId,
      }
      await client.post('/inventory/movements', payload)
      message.success('Đã ghi nhận biến động kho')
      setMovementOpen(false)
      movementForm.resetFields()
      await load()
    } catch (error) {
      if (axios.isAxiosError(error)) message.error(errorMessage(error, 'Không thể ghi nhận giao dịch'))
    }
  }

  const submitCount = async () => {
    try {
      const values = await countForm.validateFields()
      await client.post('/inventory/counts', {
        countCode: values.countCode,
        warehouseId: values.warehouseId,
        locationId: values.locationId || null,
        countDate: values.countDate.toISOString(),
        notes: values.notes || null,
        lines: values.lines,
      })
      message.success('Đã tạo phiếu kiểm kê ở trạng thái chờ duyệt')
      setCountOpen(false)
      countForm.resetFields()
      await load()
    } catch (error) {
      if (axios.isAxiosError(error)) message.error(errorMessage(error, 'Không thể tạo phiếu kiểm kê'))
    }
  }

  const approveCount = async (id: string) => {
    try {
      await client.post('/inventory/counts/' + id + '/approve')
      message.success('Đã duyệt kiểm kê và cập nhật tồn kho')
      await load()
    } catch (error) {
      message.error(errorMessage(error, 'Không thể duyệt phiếu kiểm kê'))
    }
  }

  const cancelCount = async (id: string) => {
    try {
      await client.post('/inventory/counts/' + id + '/cancel')
      message.success('Đã hủy phiếu kiểm kê; giao dịch kho được mở lại')
      await load()
    } catch (error) {
      message.error(errorMessage(error, 'Không thể hủy phiếu kiểm kê'))
    }
  }

  const filteredBalances = balances.filter(x => {
    const text = [x.cargoCode, x.cargoName, x.locationCode, x.status].join(' ').toLowerCase()
    return text.includes(query.toLowerCase())
  })

  const balanceColumns: ColumnsType<RowData> = [
    { title: 'Mã hàng', dataIndex: 'cargoCode', fixed: 'left' },
    { title: 'Tên hàng', dataIndex: 'cargoName' },
    { title: 'Vị trí', dataIndex: 'locationCode' },
    { title: 'Tồn thực tế', dataIndex: 'quantityOnHand', align: 'right' },
    { title: 'Đã giữ', dataIndex: 'quantityReserved', align: 'right' },
    { title: 'Khả dụng', dataIndex: 'quantityAvailable', align: 'right', render: v => <Typography.Text strong>{String(v ?? 0)}</Typography.Text> },
    { title: 'Trạng thái', dataIndex: 'status', render: v => <Tag color={v === 'Available' ? 'green' : v === 'Empty' ? 'default' : 'orange'}>{String(v ?? '—')}</Tag> },
    { title: 'Cập nhật', dataIndex: 'lastUpdatedAt', render: v => v ? dayjs(String(v)).format('DD/MM/YYYY HH:mm') : '—' },
  ]
  const movementColumns: ColumnsType<RowData> = [
    { title: 'Thời gian', dataIndex: 'movementDate', render: v => v ? dayjs(String(v)).format('DD/MM/YYYY HH:mm:ss') : '—' },
    { title: 'Mã hàng', dataIndex: 'cargoCode' },
    { title: 'Nghiệp vụ', dataIndex: 'movementType', render: v => <Tag color={v === 'IN' ? 'green' : v === 'OUT' ? 'volcano' : 'blue'}>{String(v)}</Tag> },
    { title: 'Vị trí nguồn', dataIndex: 'fromLocationCode' },
    { title: 'Vị trí đích', dataIndex: 'toLocationCode' },
    { title: 'Số lượng', dataIndex: 'quantity', align: 'right' },
    { title: 'Tham chiếu', dataIndex: 'referenceCode' },
    { title: 'Ghi chú', dataIndex: 'notes' },
  ]
  const countColumns: ColumnsType<RowData> = [
    { title: 'Mã phiếu', dataIndex: 'countCode' },
    { title: 'Kho', dataIndex: 'warehouseName' },
    { title: 'Ngày kiểm kê', dataIndex: 'countDate', render: v => v ? dayjs(String(v)).format('DD/MM/YYYY HH:mm') : '—' },
    { title: 'Số dòng', dataIndex: 'lines', render: v => Array.isArray(v) ? v.length : 0 },
    { title: 'Trạng thái', dataIndex: 'status', render: v => <Tag color={v === 'Approved' ? 'green' : v === 'Cancelled' ? 'default' : 'orange'}>{String(v)}</Tag> },
    { title: 'Thao tác', key: 'actions', fixed: 'right', render: (_, row) => row.status === 'Pending'
      ? <Space>
          <Popconfirm title="Duyệt phiếu kiểm kê?" description="Hệ thống sẽ điều chỉnh số tồn theo số lượng thực tế." onConfirm={() => void approveCount(row.id)}><Button type="primary" size="small" icon={<CheckOutlined />}>Duyệt</Button></Popconfirm>
          <Popconfirm title="Hủy phiếu kiểm kê?" description="Phiếu sẽ không còn khóa giao dịch tại các vị trí liên quan." onConfirm={() => void cancelCount(row.id)}><Button danger size="small" icon={<CloseCircleOutlined />}>Hủy</Button></Popconfirm>
        </Space>
      : <Tag color={row.status === 'Approved' ? 'success' : 'default'}>{row.status === 'Approved' ? 'Đã duyệt' : 'Đã hủy'}</Tag> },
  ]

  const totalOnHand = balances.reduce((sum, x) => sum + Number(x.quantityOnHand ?? 0), 0)
  const totalReserved = balances.reduce((sum, x) => sum + Number(x.quantityReserved ?? 0), 0)
  const totalAvailable = balances.reduce((sum, x) => sum + Number(x.quantityAvailable ?? 0), 0)

  return <div>
    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 12, flexWrap: 'wrap', marginBottom: 16 }}>
      <div><Typography.Title level={4} style={{ margin: 0 }}>Quản lý kho</Typography.Title><Typography.Text type="secondary">Theo dõi tồn kho, luân chuyển hàng hóa và kiểm kê thực tế</Typography.Text></div>
      <Space wrap><Button icon={<ReloadOutlined />} onClick={() => void load()}>Làm mới</Button><Button onClick={() => { movementForm.resetFields(); movementForm.setFieldsValue({ movementType: 'IN', quantity: 1 }); setMovementOpen(true) }}>Giao dịch kho</Button><Button type="primary" icon={<PlusOutlined />} onClick={() => { countForm.resetFields(); countForm.setFieldsValue({ countDate: dayjs(), lines: [{ actualQuantity: 0 }] }); setCountOpen(true) }}>Tạo phiếu kiểm kê</Button></Space>
    </div>
    <Row gutter={[12, 12]} style={{ marginBottom: 16 }}>
      <Col xs={24} sm={8}><Card size="small"><Typography.Text type="secondary">Tổng tồn thực tế</Typography.Text><Typography.Title level={3} style={{ margin: 0 }}>{totalOnHand.toLocaleString('vi-VN')}</Typography.Title></Card></Col>
      <Col xs={24} sm={8}><Card size="small"><Typography.Text type="secondary">Số lượng đang giữ</Typography.Text><Typography.Title level={3} style={{ margin: 0 }}>{totalReserved.toLocaleString('vi-VN')}</Typography.Title></Card></Col>
      <Col xs={24} sm={8}><Card size="small"><Typography.Text type="secondary">Tồn khả dụng</Typography.Text><Typography.Title level={3} style={{ margin: 0, color: '#389e0d' }}>{totalAvailable.toLocaleString('vi-VN')}</Typography.Title></Card></Col>
    </Row>
    <Tabs activeKey={tab} onChange={setTab} items={[
      { key: 'balances', label: 'Tồn kho (' + balances.length + ')' },
      { key: 'movements', label: 'Lịch sử giao dịch (' + movements.length + ')' },
      { key: 'counts', label: 'Kiểm kê (' + counts.length + ')' },
      { key: 'reports', label: 'Báo cáo sức chứa' },
    ]} />
    {tab === 'balances' && <Input allowClear prefix={<SearchOutlined />} placeholder="Tìm theo mã hàng, tên hàng, vị trí..." value={query} onChange={e => setQuery(e.target.value)} style={{ maxWidth: 420, marginBottom: 12 }} />}
    {tab === 'movements' && <Space wrap style={{ marginBottom: 12 }}>
      <Select allowClear placeholder="Loại giao dịch" style={{ width: 160 }} value={movementTypeFilter}
        onChange={setMovementTypeFilter} options={[
          { label: 'Nhập kho', value: 'IN' }, { label: 'Xuất kho', value: 'OUT' },
          { label: 'Điều chuyển', value: 'TRANSFER' }, { label: 'Điều chỉnh', value: 'ADJUSTMENT' },
        ]} />
      <Select allowClear showSearch optionFilterProp="label" placeholder="Vị trí liên quan"
        style={{ width: 220 }} value={movementLocationFilter} onChange={setMovementLocationFilter}
        options={locationOptions} />
      <DatePicker showTime placeholder="Từ ngày" value={movementFrom}
        onChange={setMovementFrom} format="DD/MM/YYYY HH:mm" />
      <DatePicker showTime placeholder="Đến ngày" value={movementTo}
        onChange={setMovementTo} format="DD/MM/YYYY HH:mm" />
      <Input allowClear placeholder="Mã tham chiếu" value={movementReferenceFilter}
        onChange={e => setMovementReferenceFilter(e.target.value)} style={{ width: 180 }} />
      <Button type="primary" icon={<SearchOutlined />} onClick={() => void searchMovements()}>Lọc giao dịch</Button>
      <Button onClick={() => void resetMovementFilters()}>Xóa lọc</Button>
    </Space>}
    {tab === 'reports' && summary && <div>
      <Row gutter={[12, 12]} style={{ marginBottom: 16 }}>
        <Col xs={24} sm={8}><Card size="small"><Typography.Text type="secondary">Số vị trí</Typography.Text><Typography.Title level={3} style={{ margin: 0 }}>{String(summary.locationCount ?? 0)}</Typography.Title></Card></Col>
        <Col xs={24} sm={8}><Card size="small"><Typography.Text type="secondary">Vị trí đang có hàng</Typography.Text><Typography.Title level={3} style={{ margin: 0 }}>{String(summary.occupiedLocationCount ?? 0)}</Typography.Title></Card></Col>
        <Col xs={24} sm={8}><Card size="small"><Typography.Text type="secondary">Tổng tồn khả dụng</Typography.Text><Typography.Title level={3} style={{ margin: 0 }}>{Number(summary.quantityAvailable ?? 0).toLocaleString('vi-VN')}</Typography.Title></Card></Col>
      </Row>
      <Table rowKey="warehouseId" loading={loading} dataSource={Array.isArray(summary.warehouses) ? summary.warehouses as RowData[] : []}
        columns={[
          { title: 'Mã kho', dataIndex: 'warehouseCode' },
          { title: 'Tên kho', dataIndex: 'warehouseName' },
          { title: 'Vị trí có hàng', dataIndex: 'occupiedLocationCount' },
          { title: 'Tổng vị trí', dataIndex: 'locationCount' },
          { title: 'Tồn thực tế', dataIndex: 'quantityOnHand', align: 'right' },
          { title: 'Đã giữ', dataIndex: 'quantityReserved', align: 'right' },
          { title: 'Khả dụng', dataIndex: 'quantityAvailable', align: 'right' },
          { title: 'Trọng lượng (ước tính)', dataIndex: 'occupiedWeight', align: 'right', render: v => Number(v ?? 0).toLocaleString('vi-VN') },
          { title: 'Thể tích (ước tính)', dataIndex: 'occupiedVolume', align: 'right', render: v => Number(v ?? 0).toLocaleString('vi-VN') },
        ]}
        expandable={{ expandedRowRender: row => <Table rowKey="locationId" size="small" pagination={false}
          dataSource={Array.isArray(row.locations) ? row.locations as RowData[] : []}
          columns={[
            { title: 'Vị trí', dataIndex: 'locationCode' },
            { title: 'Tồn', dataIndex: 'quantityOnHand' },
            { title: 'Trọng lượng', dataIndex: 'occupiedWeight', render: v => Number(v ?? 0).toLocaleString('vi-VN') },
            { title: 'Tải trọng tối đa', dataIndex: 'maxWeight', render: v => v == null ? 'Không giới hạn' : Number(v).toLocaleString('vi-VN') },
            { title: 'Dùng tải trọng', dataIndex: 'weightUsagePercent', render: v => v == null ? '—' : <Tag color={Number(v) >= 90 ? 'red' : Number(v) >= 75 ? 'orange' : 'green'}>{String(v)}%</Tag> },
            { title: 'Thể tích', dataIndex: 'occupiedVolume', render: v => Number(v ?? 0).toLocaleString('vi-VN') },
            { title: 'Thể tích tối đa', dataIndex: 'maxVolume', render: v => v == null ? 'Không giới hạn' : Number(v).toLocaleString('vi-VN') },
            { title: 'Dùng thể tích', dataIndex: 'volumeUsagePercent', render: v => v == null ? '—' : <Tag color={Number(v) >= 90 ? 'red' : Number(v) >= 75 ? 'orange' : 'green'}>{String(v)}%</Tag> },
          ]} />}}
      />
      <Typography.Paragraph type="secondary">Trọng lượng và thể tích được ước tính theo thông tin hàng hóa đã khai báo. Vị trí không cấu hình giới hạn sẽ không có tỷ lệ sử dụng.</Typography.Paragraph>
    </div>}
    {tab === 'balances' ? <Table rowKey="id" loading={loading} dataSource={filteredBalances} columns={balanceColumns} scroll={{ x: 1100 }} pagination={{ pageSize: 10, showSizeChanger: true, showTotal: n => 'Tổng ' + n + ' vị trí tồn' }} />
      : tab === 'movements' ? <Table rowKey="id" loading={loading} dataSource={movements} columns={movementColumns} scroll={{ x: 1200 }} pagination={{ pageSize: 10, showSizeChanger: true }} />
      : tab === 'counts' ? <Table rowKey="id" loading={loading} dataSource={counts} columns={countColumns} scroll={{ x: 900 }} expandable={{ expandedRowRender: row => <Table rowKey="id" size="small" pagination={false} dataSource={Array.isArray(row.lines) ? row.lines as RowData[] : []} columns={[{ title: 'Mã hàng', dataIndex: 'cargoCode' }, { title: 'Vị trí', dataIndex: 'locationCode' }, { title: 'Tồn hệ thống', dataIndex: 'systemQuantity' }, { title: 'Thực tế', dataIndex: 'actualQuantity' }, { title: 'Chênh lệch', dataIndex: 'difference', render: v => <Typography.Text type={Number(v) < 0 ? 'danger' : Number(v) > 0 ? 'success' : 'secondary'}>{String(v)}</Typography.Text> }, { title: 'Ghi chú', dataIndex: 'notes' }]} /> }} pagination={{ pageSize: 10 }} /> : null}

    <Modal title="Ghi nhận giao dịch kho" open={movementOpen} onCancel={() => setMovementOpen(false)} onOk={() => void submitMovement()} okText="Ghi nhận" cancelText="Hủy" destroyOnHidden>
      <Form form={movementForm} layout="vertical">
        <Form.Item name="cargoId" label="Hàng hóa" rules={[{ required: true, message: 'Chọn hàng hóa' }]}><Select showSearch optionFilterProp="label" options={cargoOptions} placeholder="Chọn hàng hóa" /></Form.Item>
        <Form.Item name="movementType" label="Loại nghiệp vụ" rules={[{ required: true }]}><Select options={[{ label: 'Nhập kho', value: 'IN' }, { label: 'Xuất kho', value: 'OUT' }, { label: 'Điều chuyển', value: 'TRANSFER' }]} /></Form.Item>
        {movementType !== 'IN' && <Form.Item name="fromLocationId" label="Vị trí nguồn" rules={[{ required: true, message: 'Chọn vị trí nguồn' }]}><Select showSearch optionFilterProp="label" options={locationOptions} placeholder="Chọn vị trí xuất/chuyển" /></Form.Item>}
        {movementType !== 'OUT' && <Form.Item name="toLocationId" label="Vị trí đích" rules={[{ required: true, message: 'Chọn vị trí đích' }]}><Select showSearch optionFilterProp="label" options={locationOptions} placeholder="Chọn vị trí nhập/nhận" /></Form.Item>}
        <Form.Item name="quantity" label="Số lượng" rules={[{ required: true, message: 'Nhập số lượng' }]}><InputNumber min={0.001} precision={3} style={{ width: '100%' }} /></Form.Item>
        <Form.Item name="referenceCode" label="Mã tham chiếu"><Input maxLength={100} /></Form.Item>
        <Form.Item name="notes" label="Ghi chú"><Input.TextArea rows={2} maxLength={500} /></Form.Item>
      </Form>
    </Modal>

    <Modal title="Tạo phiếu kiểm kê" open={countOpen} onCancel={() => setCountOpen(false)} onOk={() => void submitCount()} okText="Tạo phiếu" cancelText="Hủy" width={760} destroyOnHidden>
      <Form form={countForm} layout="vertical" onValuesChange={changed => { if (Object.prototype.hasOwnProperty.call(changed, 'warehouseId')) countForm.setFieldsValue({ locationId: undefined, lines: (countForm.getFieldValue('lines') ?? []).map((line: CountLine) => ({ ...line, locationId: undefined })) }) }}>
        <Row gutter={12}>
          <Col xs={24} md={12}><Form.Item name="countCode" label="Mã phiếu kiểm kê" rules={[{ required: true, message: 'Nhập mã phiếu' }]}><Input maxLength={50} /></Form.Item></Col>
          <Col xs={24} md={12}><Form.Item name="warehouseId" label="Kho" rules={[{ required: true, message: 'Chọn kho' }]}><Select showSearch optionFilterProp="label" options={warehouseOptions} /></Form.Item></Col>
          <Col xs={24} md={12}><Form.Item name="countDate" label="Ngày kiểm kê" rules={[{ required: true }]}><DatePicker showTime style={{ width: '100%' }} format="DD/MM/YYYY HH:mm" /></Form.Item></Col>
          <Col xs={24} md={12}><Form.Item name="locationId" label="Giới hạn vị trí (không bắt buộc)"><Select allowClear showSearch optionFilterProp="label" options={countLocationOptions} /></Form.Item></Col>
        </Row>
        <Form.Item name="notes" label="Ghi chú"><Input.TextArea rows={2} /></Form.Item>
        <Typography.Text strong>Các mặt hàng kiểm kê</Typography.Text>
        <Form.List name="lines">
          {(fields, { add, remove }) => <div style={{ marginTop: 8 }}>
            {fields.map(({ key, name, ...rest }) => <Card size="small" key={key} style={{ marginBottom: 8 }} extra={<Button danger type="link" onClick={() => remove(name)}>Xóa dòng</Button>}>
              <Row gutter={8}>
                <Col xs={24} md={10}><Form.Item {...rest} name={[name, 'cargoId']} label="Hàng hóa" rules={[{ required: true }]}><Select showSearch optionFilterProp="label" options={cargoOptions} /></Form.Item></Col>
                <Col xs={24} md={8}><Form.Item {...rest} name={[name, 'locationId']} label="Vị trí" rules={[{ required: true }]}><Select showSearch optionFilterProp="label" options={countLocationOptions} /></Form.Item></Col>
                <Col xs={24} md={6}><Form.Item {...rest} name={[name, 'actualQuantity']} label="Thực tế" rules={[{ required: true }]}><InputNumber min={0} precision={3} style={{ width: '100%' }} /></Form.Item></Col>
                <Col span={24}><Form.Item {...rest} name={[name, 'notes']} label="Ghi chú"><Input /></Form.Item></Col>
              </Row>
            </Card>)}
            <Button type="dashed" block icon={<PlusOutlined />} onClick={() => add({ actualQuantity: 0 })}>Thêm mặt hàng</Button>
          </div>}
        </Form.List>
      </Form>
      <Typography.Paragraph type="secondary" style={{ marginTop: 12, marginBottom: 0 }}>Phiếu mới ở trạng thái chờ duyệt. Khi duyệt, hệ thống sẽ đối chiếu số thực tế và tự ghi nhận chênh lệch vào lịch sử kho.</Typography.Paragraph>
    </Modal>
  </div>
}

import { useState } from 'react'
import { Alert, Button, Card, Col, Descriptions, Input, Row, Space, Spin, Table, Tag, Typography } from 'antd'
import { SearchOutlined } from '@ant-design/icons'
import axios, { type AxiosInstance } from 'axios'
import type { ColumnsType } from 'antd/es/table'

type RowData = { id: string; [key: string]: unknown }
type Trace = {
  cargo: RowData
  shipment: RowData
  billsOfLading: RowData[]
  receipts: RowData[]
  inspections: RowData[]
  discrepancies: RowData[]
  holds: RowData[]
  inventoryBalances: RowData[]
  movements: RowData[]
}

export default function CargoTraceabilityPanel({ client }: { client: AxiosInstance }) {
  const [code, setCode] = useState('')
  const [trace, setTrace] = useState<Trace | null>(null)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')
  const lookup = async () => {
    const value = code.trim()
    if (!value) { setError('Vui lòng nhập mã cargo cần tra cứu.'); return }
    setLoading(true); setError(''); setTrace(null)
    try {
      const response = await client.get('/inbound/cargo/' + encodeURIComponent(value) + '/traceability')
      setTrace(response.data as Trace)
    } catch (e) {
      const status = axios.isAxiosError(e) ? e.response?.status : undefined
      const detail = axios.isAxiosError(e) ? (e.response?.data as { message?: string } | undefined)?.message : undefined
      setError(status === 404 ? 'Không tìm thấy mã cargo này.' : detail ?? 'Không thể tải lịch sử truy vết.')
    } finally { setLoading(false) }
  }
  const table = (data: RowData[] | undefined, columns: ColumnsType<RowData>) =>
    <Table size="small" rowKey="id" dataSource={data ?? []} columns={columns} pagination={{ pageSize: 5, size: 'small' }} scroll={{ x: 700 }} />
  return <div>
    <Card title="Truy vết hàng hóa" style={{ marginBottom: 16 }}>
      <Typography.Paragraph type="secondary">Tra cứu xuyên suốt thông tin lô hàng, vận đơn, phiếu nhập, kiểm tra, sai lệch, Cargo Hold, tồn kho và lịch sử dịch chuyển theo mã cargo.</Typography.Paragraph>
      <Space.Compact style={{ width: '100%', maxWidth: 560 }}>
        <Input value={code} onChange={e => setCode(e.target.value)} onPressEnter={() => void lookup()} placeholder="Nhập mã cargo" allowClear />
        <Button type="primary" icon={<SearchOutlined />} loading={loading} onClick={() => void lookup()}>Tra cứu</Button>
      </Space.Compact>
      {error && <Alert style={{ marginTop: 12 }} type="warning" showIcon message={error} />}
    </Card>
    {loading && <div style={{ padding: 32, textAlign: 'center' }}><Spin /></div>}
    {trace && <>
      <Card title="Thông tin hàng hóa" style={{ marginBottom: 16 }}>
        <Descriptions bordered size="small" column={{ xs: 1, sm: 2, md: 3 }}>
          <Descriptions.Item label="Mã cargo">{String(trace.cargo.cargoCode ?? '—')}</Descriptions.Item>
          <Descriptions.Item label="Tên hàng">{String(trace.cargo.cargoName ?? '—')}</Descriptions.Item>
          <Descriptions.Item label="Số lượng khai báo">{String(trace.cargo.quantity ?? '—')} {String(trace.cargo.unit ?? '')}</Descriptions.Item>
          <Descriptions.Item label="Mã shipment">{String(trace.shipment.shipmentCode ?? '—')}</Descriptions.Item>
          <Descriptions.Item label="Khách hàng">{String(trace.shipment.customerName ?? '—')}</Descriptions.Item>
          <Descriptions.Item label="Trạng thái shipment"><Tag>{String(trace.shipment.status ?? '—')}</Tag></Descriptions.Item>
        </Descriptions>
      </Card>
      <Row gutter={[12, 12]}>
        <Col xs={24} xl={12}><Card title={`Vận đơn (${trace.billsOfLading?.length ?? 0})`}>{table(trace.billsOfLading,[{title:'Số B/L',dataIndex:'blNumber'},{title:'Người gửi',dataIndex:'shipper'},{title:'Người nhận',dataIndex:'consignee'}])}</Card></Col>
        <Col xs={24} xl={12}><Card title={`Phiếu nhập liên kết (${trace.receipts?.length ?? 0})`}>{table(trace.receipts,[{title:'Mã phiếu',dataIndex:'receiptCode'},{title:'Container',dataIndex:'containerNumber'},{title:'Ngày nhận',dataIndex:'receivedAt'},{title:'Trạng thái',dataIndex:'status',render:v=><Tag>{String(v)}</Tag>}])}</Card></Col>
        <Col xs={24}><Card title={`Lịch sử kiểm tra (${trace.inspections?.length ?? 0})`}>{table(trace.inspections,[{title:'Mã kiểm tra',dataIndex:'inspectionCode'},{title:'Loại',dataIndex:'inspectionType'},{title:'Dự kiến',dataIndex:'expectedQuantity'},{title:'Thực tế',dataIndex:'actualQuantity'},{title:'Tình trạng',dataIndex:'condition'},{title:'Trạng thái',dataIndex:'status',render:v=><Tag>{String(v)}</Tag>},{title:'Thời điểm',dataIndex:'inspectedAt'}])}</Card></Col>
        <Col xs={24} xl={12}><Card title={`Sai lệch (${trace.discrepancies?.length ?? 0})`}>{table(trace.discrepancies,[{title:'Mã',dataIndex:'discrepancyCode'},{title:'Loại',dataIndex:'discrepancyType'},{title:'Mức độ',dataIndex:'severity'},{title:'Trạng thái',dataIndex:'status',render:v=><Tag color={v==='Open'?'error':'success'}>{String(v)}</Tag>},{title:'Mô tả',dataIndex:'description'}])}</Card></Col>
        <Col xs={24} xl={12}><Card title={`Cargo Hold (${trace.holds?.length ?? 0})`}>{table(trace.holds,[{title:'Mã hold',dataIndex:'holdCode'},{title:'Lý do',dataIndex:'holdReason'},{title:'Trạng thái',dataIndex:'status',render:v=><Tag color={v==='Active'?'error':'success'}>{String(v)}</Tag>},{title:'Ngày giữ',dataIndex:'heldAt'},{title:'Ngày giải phóng',dataIndex:'releasedAt'}])}</Card></Col>
        <Col xs={24}><Card title={`Tồn kho theo vị trí (${trace.inventoryBalances?.length ?? 0})`}>{table(trace.inventoryBalances,[{title:'Vị trí',dataIndex:'locationCode'},{title:'Tồn thực tế',dataIndex:'quantityOnHand'},{title:'Đã giữ',dataIndex:'quantityReserved'},{title:'Khả dụng',dataIndex:'quantityAvailable'},{title:'Trạng thái',dataIndex:'status'}])}</Card></Col>
        <Col xs={24}><Card title={`Lịch sử dịch chuyển (${trace.movements?.length ?? 0})`}>{table(trace.movements,[{title:'Thời gian',dataIndex:'movementDate'},{title:'Nghiệp vụ',dataIndex:'movementType',render:v=><Tag color={v==='IN'?'success':v==='OUT'?'volcano':'processing'}>{String(v)}</Tag>},{title:'Số lượng',dataIndex:'quantity'},{title:'Từ vị trí',dataIndex:'fromLocationCode'},{title:'Đến vị trí',dataIndex:'toLocationCode'},{title:'Tham chiếu',dataIndex:'referenceCode'},{title:'Ghi chú',dataIndex:'notes'}])}</Card></Col>
      </Row>
    </>}
  </div>
}

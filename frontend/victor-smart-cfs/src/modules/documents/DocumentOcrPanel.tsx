import { useCallback, useEffect, useState } from 'react'
import { Alert, Button, Card, Descriptions, Input, Space, Tag, Typography, Upload, message, Collapse, Select } from 'antd'
import { FileSearchOutlined, InboxOutlined, SaveOutlined, LinkOutlined } from '@ant-design/icons'
import type { UploadFile } from 'antd'
import axios, { type AxiosInstance } from 'axios'

type OcrResult = {
  fileName: string
  documentType: string
  documentTypeConfidence: number
  pageCount: number
  extractedFields: Record<string, string | string[] | null>
  fullText: string
  fullTextTruncated?: boolean
  reviewRequired: boolean
  engine: string
  extractionProvider?: 'rules' | 'openai'
  extractionModel?: string | null
  confidenceByField?: Record<string, number | null>
  warnings?: string[]
}
type OcrHistoryItem = {
  id: string
  requestCode: string
  status: string
  requestedAt: string
  completedAt?: string | null
  errorMessage?: string | null
  result?: { outputData?: string | null; generatedAt?: string; status?: string } | null
}

export default function DocumentOcrPanel({ client, selectedDocumentId }: { client: AxiosInstance; selectedDocumentId?: string | null }) {
  const [file, setFile] = useState<File | null>(null)
  const [result, setResult] = useState<OcrResult | null>(null)
  const [history, setHistory] = useState<OcrHistoryItem[]>([])
  const [reviewFields, setReviewFields] = useState<Record<string, string>>({})
  const [reviewRequestId, setReviewRequestId] = useState<string | null>(null)
  const [reconciliation, setReconciliation] = useState<Record<string, unknown> | null>(null)
  const [reconciling, setReconciling] = useState(false)
  const [loading, setLoading] = useState(false)
  const [savingReview, setSavingReview] = useState(false)
  const [historyLoading, setHistoryLoading] = useState(false)
  const [draftShipmentId, setDraftShipmentId] = useState<string>()
  const [draftContainerId, setDraftContainerId] = useState<string>()
  const [creatingDraft, setCreatingDraft] = useState(false)

  const loadHistory = useCallback(async () => {
    if (!selectedDocumentId) { setHistory([]); return [] as OcrHistoryItem[] }
    setHistoryLoading(true)
    try {
      const response = await client.get<OcrHistoryItem[]>('/documents/' + selectedDocumentId + '/ocr-history')
      setHistory(response.data)
      return response.data
    } catch {
      message.error('Không thể tải lịch sử OCR của hồ sơ.')
      return [] as OcrHistoryItem[]
    } finally { setHistoryLoading(false) }
  }, [client, selectedDocumentId])

  useEffect(() => { void loadHistory() }, [loadHistory])

  const recognize = async () => {
    if (!selectedDocumentId && !file) { message.warning('Chọn hồ sơ đã có tệp hoặc tải một tệp mới.'); return }
    const data = new FormData()
    if (file) data.append('file', file)
    setLoading(true)
    setResult(null)
    setReviewRequestId(null)
    setReconciliation(null)
    try {
      const response = selectedDocumentId && !file
        ? await client.post<OcrResult>('/documents/' + selectedDocumentId + '/ocr', undefined, { timeout: 180000 })
        : await client.post<OcrResult>('/documents/ocr', data, { headers: { 'Content-Type': 'multipart/form-data' }, timeout: 180000 })
      setResult(response.data)
      setReviewFields(Object.fromEntries(Object.entries(response.data.extractedFields ?? {}).map(([key, value]) => [key, Array.isArray(value) ? value.join(', ') : value ?? ''])))
      message.success('Đã nhận diện xong. Kết quả đã được lưu vào lịch sử AI.')
      const refreshed = await loadHistory()
      if (selectedDocumentId) {
        const latest = refreshed.find(item => item.status === 'Completed' && item.result?.outputData)
        if (latest) setReviewRequestId(latest.id)
      }
    } catch (error) {
      const detail = axios.isAxiosError(error) ? String((error.response?.data as { detail?: string; message?: string } | undefined)?.detail ?? (error.response?.data as { message?: string } | undefined)?.message ?? 'Không thể xử lý chứng từ') : 'Không thể xử lý chứng từ'
      message.error(detail)
    } finally { setLoading(false) }
  }

  const saveReview = async () => {
    if (!selectedDocumentId || !reviewRequestId) return
    setSavingReview(true)
    try {
      await client.put('/documents/' + selectedDocumentId + '/ocr-history/' + reviewRequestId + '/review', { fields: reviewFields })
      message.success('Đã lưu dữ liệu OCR đã được nhân viên rà soát.')
      await loadHistory()
    } catch (error) {
      const detail = axios.isAxiosError(error) ? String((error.response?.data as { message?: string } | undefined)?.message ?? 'Không thể lưu kết quả rà soát') : 'Không thể lưu kết quả rà soát'
      message.error(detail)
    } finally { setSavingReview(false) }
  }

  const reconcile = async () => {
    if (!selectedDocumentId || !reviewRequestId) return
    setReconciling(true)
    try {
      const response = await client.get<Record<string, unknown>>('/documents/' + selectedDocumentId + '/ocr-history/' + reviewRequestId + '/reconciliation')
      setReconciliation(response.data)
      message.success('Đã đối chiếu thông tin OCR với dữ liệu hiện có trong kho.')
    } catch (error) {
      const detail = axios.isAxiosError(error) ? String((error.response?.data as { message?: string } | undefined)?.message ?? 'Không thể đối chiếu dữ liệu') : 'Không thể đối chiếu dữ liệu'
      message.error(detail)
    } finally { setReconciling(false) }
  }

  const createInboundDraft = async () => {
    if (!selectedDocumentId || !reviewRequestId || !draftShipmentId || !draftContainerId) {
      message.warning('Chọn lô hàng và container đã được đối chiếu trước khi lập phiếu.')
      return
    }
    setCreatingDraft(true)
    try {
      const response = await client.post('/documents/' + selectedDocumentId + '/ocr-history/' + reviewRequestId + '/inbound-draft', {
        shipmentId: draftShipmentId, containerId: draftContainerId,
      })
      message.success(String(response.data?.message ?? 'Đã tạo phiếu nhập chờ kiểm đếm.'))
    } catch (error) {
      const detail = axios.isAxiosError(error) ? String((error.response?.data as { message?: string } | undefined)?.message ?? 'Không thể tạo phiếu nhập nháp') : 'Không thể tạo phiếu nhập nháp'
      message.error(detail)
    } finally { setCreatingDraft(false) }
  }

  const display = (value: string | string[] | null) => Array.isArray(value) ? value.join(', ') : value || 'Không nhận diện được'
  return <Card title={<Space><FileSearchOutlined />OCR chứng từ bằng AI</Space>} style={{ marginBottom: 16 }}>
    <Typography.Paragraph type="secondary">
      {selectedDocumentId
        ? 'Đang xử lý tệp đã lưu trong kho chứng từ. Mỗi lần chạy OCR được lưu thành một yêu cầu AI và có thể xem lại lịch sử.'
        : 'Tải PDF hoặc ảnh Bill of Lading, Packing List, Cargo Manifest hay Commercial Invoice để nhận diện thử.'}
      {' '}AI chỉ trích xuất dữ liệu; nhân viên phải kiểm tra trước khi sử dụng.
    </Typography.Paragraph>
    {!selectedDocumentId && <Upload.Dragger accept=".pdf,.png,.jpg,.jpeg,.tif,.tiff" maxCount={1} beforeUpload={f => { setFile(f); setResult(null); return false }} onRemove={() => { setFile(null); setResult(null) }} fileList={file ? [{ uid: 'ocr-file', name: file.name, status: 'done' } as UploadFile] : []}>
      <p className="ant-upload-drag-icon"><InboxOutlined /></p>
      <p className="ant-upload-text">Nhấn hoặc kéo thả chứng từ vào đây</p>
      <p className="ant-upload-hint">PDF, PNG, JPG, TIFF · tối đa 20 MB · PDF tối đa 15 trang</p>
    </Upload.Dragger>}
    <Button type="primary" icon={<FileSearchOutlined />} onClick={() => void recognize()} loading={loading} disabled={!selectedDocumentId && !file} style={{ marginTop: 12 }}>
      {selectedDocumentId ? 'Phân tích tệp đã lưu' : 'Phân tích chứng từ'}
    </Button>
    {result && <>
      <Alert style={{ marginTop: 16 }} type="warning" showIcon message="Kết quả AI cần được nhân viên kiểm tra trước khi sử dụng." />
      {(result.warnings ?? []).map((warning, index) => <Alert key={index} style={{ marginTop: 8 }} type="warning" showIcon message={warning} />)}
      <Descriptions bordered size="small" column={{ xs: 1, sm: 2 }} style={{ marginTop: 12 }}>
        <Descriptions.Item label="Tệp">{result.fileName}</Descriptions.Item>
        <Descriptions.Item label="Loại chứng từ"><Tag color="blue">{result.documentType}</Tag></Descriptions.Item>
        <Descriptions.Item label="Độ tin cậy phân loại">{Math.round(result.documentTypeConfidence * 100)}%</Descriptions.Item>
        <Descriptions.Item label="Số trang">{result.pageCount}</Descriptions.Item>
        {result.fullTextTruncated && <Descriptions.Item label="Giới hạn văn bản">Đã cắt ở 50.000 ký tự</Descriptions.Item>}
        <Descriptions.Item label="Bộ trích xuất">{result.extractionProvider === 'openai' ? `OpenAI · ${result.extractionModel ?? 'model'}` : 'Quy tắc dự phòng'}</Descriptions.Item>
        {Object.entries(result.extractedFields).map(([key, value]) => <Descriptions.Item key={key} label={result.confidenceByField?.[key] != null ? `${key} · ${Math.round((result.confidenceByField[key] ?? 0) * 100)}%` : key}>
          {selectedDocumentId
            ? <Input value={reviewFields[key] ?? ''} onChange={event => setReviewFields(current => ({ ...current, [key]: event.target.value }))} />
            : display(value)}
        </Descriptions.Item>)}
      </Descriptions>
      {selectedDocumentId && <Space style={{ marginTop: 12 }}>
        <Button type="primary" icon={<SaveOutlined />} onClick={() => void saveReview()} loading={savingReview} disabled={!reviewRequestId}>
          Lưu kết quả đã kiểm tra
        </Button>
        <Typography.Text type="secondary">Chỉ lưu dữ liệu đã rà soát, chưa tạo phiếu nhập hoặc cộng tồn kho.</Typography.Text>
      </Space>}
      {selectedDocumentId && <Space style={{ marginTop: 12 }}>
        <Button icon={<LinkOutlined />} onClick={() => void reconcile()} loading={reconciling} disabled={!reviewRequestId}>
          Đối chiếu với dữ liệu kho
        </Button>
        <Typography.Text type="secondary">Chỉ tìm hồ sơ trùng khớp, chưa tạo phiếu nhập hoặc cập nhật tồn.</Typography.Text>
      </Space>}
      {reconciliation && <Card size="small" title="Kết quả đối chiếu" style={{ marginTop: 12 }}>
        <Descriptions size="small" column={1}>
          <Descriptions.Item label="Số vận đơn OCR">{String(reconciliation.extractedBillOfLadingNumber ?? 'Không nhận diện được')}</Descriptions.Item>
          <Descriptions.Item label="Số container OCR">{Array.isArray(reconciliation.extractedContainerNumbers) ? reconciliation.extractedContainerNumbers.join(', ') : 'Không nhận diện được'}</Descriptions.Item>
          <Descriptions.Item label="Lô hàng liên kết">{(reconciliation.linkedShipment as { shipmentCode?: string } | null)?.shipmentCode ?? 'Chưa liên kết'}</Descriptions.Item>
          <Descriptions.Item label="Vận đơn trùng khớp">{Array.isArray(reconciliation.billOfLadingMatches) ? reconciliation.billOfLadingMatches.length : 0}</Descriptions.Item>
          <Descriptions.Item label="Container tìm thấy">{Array.isArray(reconciliation.containerMatches) ? reconciliation.containerMatches.length : 0}</Descriptions.Item>
        </Descriptions>
        {Array.isArray(reconciliation.warnings) && reconciliation.warnings.length > 0
          ? <Alert type="warning" showIcon message="Cần kiểm tra đối chiếu" description={(reconciliation.warnings as string[]).join(' ')} />
          : <Alert type="success" showIcon message="Không phát hiện cảnh báo đối chiếu tự động." />}
        <Typography.Paragraph type="secondary" style={{ marginTop: 12 }}>
          Chỉ lập phiếu nháp khi đã rà soát kết quả OCR và xác nhận đúng lô hàng/container. Phiếu ở trạng thái Pending, chưa cộng tồn kho.
        </Typography.Paragraph>
        <Space wrap>
          <Select
            placeholder="Chọn lô hàng"
            style={{ minWidth: 220 }}
            value={draftShipmentId}
            onChange={value => setDraftShipmentId(value)}
            options={[
              ...((Array.isArray(reconciliation.billOfLadingMatches) ? reconciliation.billOfLadingMatches : []) as Array<{ shipmentId: string; shipmentCode: string }>).map(x => ({ value: x.shipmentId, label: x.shipmentCode })),
              ...((reconciliation.linkedShipment ? [reconciliation.linkedShipment] : []) as Array<{ id: string; shipmentCode: string }>).map(x => ({ value: x.id, label: x.shipmentCode })),
            ].filter((x, i, all) => all.findIndex(y => y.value === x.value) === i)}
          />
          <Select
            placeholder="Chọn container"
            style={{ minWidth: 220 }}
            value={draftContainerId}
            onChange={value => setDraftContainerId(value)}
            options={((Array.isArray(reconciliation.containerMatches) ? reconciliation.containerMatches : []) as Array<{ id: string; containerNumber: string }>).map(x => ({ value: x.id, label: x.containerNumber }))}
          />
          <Button type="primary" icon={<InboxOutlined />} onClick={() => void createInboundDraft()} loading={creatingDraft}
            disabled={!reviewRequestId || !draftShipmentId || !draftContainerId}>
            Tạo phiếu nhập chờ xác nhận
          </Button>
        </Space>
      </Card>}
      <Typography.Title level={5} style={{ marginTop: 16 }}>Văn bản OCR thô</Typography.Title>
      <pre style={{ whiteSpace: 'pre-wrap', maxHeight: 280, overflow: 'auto', background: '#f5f5f5', padding: 12, borderRadius: 8 }}>{result.fullText}</pre>
    </>}
    {selectedDocumentId && <Card size="small" title="Lịch sử xử lý OCR đã lưu" loading={historyLoading} style={{ marginTop: 16 }}>
      {history.length === 0 ? <Typography.Text type="secondary">Chưa có lần xử lý OCR nào cho chứng từ này.</Typography.Text> :
        <Collapse items={history.map(item => {
          let parsed: OcrResult | null = null
          try { if (item.result?.outputData) parsed = JSON.parse(item.result.outputData) as OcrResult } catch { parsed = null }
          const status = item.result?.status ?? item.status
          return {
            key: item.id,
            label: <Space><Tag color={status === 'Reviewed' || status === 'Completed' ? 'success' : status === 'Failed' ? 'error' : 'processing'}>{status}</Tag><Typography.Text>{new Date(item.requestedAt).toLocaleString()}</Typography.Text></Space>,
            children: parsed ? <Descriptions size="small" bordered column={1}>
              <Descriptions.Item label="Loại chứng từ">{parsed.documentType}</Descriptions.Item>
              <Descriptions.Item label="Độ tin cậy">{Math.round(parsed.documentTypeConfidence * 100)}%</Descriptions.Item>
              {Object.entries(parsed.extractedFields ?? {}).map(([key, value]) => <Descriptions.Item key={key} label={key}>{display(value)}</Descriptions.Item>)}
            </Descriptions> : <Typography.Text type="secondary">{item.errorMessage || 'Không có dữ liệu kết quả.'}</Typography.Text>
          }
        })} />}
    </Card>}
  </Card>
}

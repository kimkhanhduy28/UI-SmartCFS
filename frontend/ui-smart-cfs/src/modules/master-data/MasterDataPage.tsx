import { useCallback, useEffect, useState } from 'react'
import { App, Button, Form, Input, InputNumber, Modal, Popconfirm, Select, Space, Switch, Table, Tabs, Tag, Typography } from 'antd'
import { DeleteOutlined, EditOutlined, PlusOutlined, ReloadOutlined } from '@ant-design/icons'
import axios, { type AxiosInstance } from 'axios'
import type { ColumnsType } from 'antd/es/table'

type RecordRow = { id:string; [key:string]: unknown }
type Field = {name:string;label:string;required?:boolean;type?:'number'|'select'|'textarea'|'switch';options?:{label:string;value:string}[];min?:number}
type Resource = {key:string;title:string;path:string;fields:Field[];columns:{title:string;dataIndex:string;render?:(value:unknown,row:RecordRow)=>React.ReactNode}[]}
const resources:Resource[]=[
 {key:'customers',title:'Khách hàng',path:'/master-data/customers',fields:[
  {name:'customerCode',label:'Mã khách hàng',required:true},{name:'companyName',label:'Tên công ty',required:true},{name:'taxCode',label:'Mã số thuế'},{name:'contactPerson',label:'Người liên hệ'},{name:'email',label:'Email'},{name:'phoneNumber',label:'Số điện thoại'},{name:'address',label:'Địa chỉ'}],
  columns:[{title:'Mã KH',dataIndex:'customerCode'},{title:'Tên công ty',dataIndex:'companyName'},{title:'Mã số thuế',dataIndex:'taxCode'},{title:'Người liên hệ',dataIndex:'contactPerson'},{title:'Điện thoại',dataIndex:'phoneNumber'}]},
 {key:'warehouses',title:'Kho hàng',path:'/master-data/warehouses',fields:[
  {name:'warehouseCode',label:'Mã kho',required:true},{name:'warehouseName',label:'Tên kho',required:true},{name:'address',label:'Địa chỉ',type:'textarea'},{name:'description',label:'Mô tả',type:'textarea'},{name:'totalArea',label:'Tổng diện tích (m²)',type:'number',min:0}],
  columns:[{title:'Mã kho',dataIndex:'warehouseCode'},{title:'Tên kho',dataIndex:'warehouseName'},{title:'Địa chỉ',dataIndex:'address'},{title:'Diện tích (m²)',dataIndex:'totalArea'}]},
 {key:'zones',title:'Khu vực kho',path:'/master-data/zones',fields:[
  {name:'warehouseId',label:'Kho',required:true,type:'select'},{name:'zoneCode',label:'Mã khu vực',required:true},{name:'zoneName',label:'Tên khu vực',required:true},{name:'description',label:'Mô tả',type:'textarea'}],
  columns:[{title:'Kho',dataIndex:'warehouseCode'},{title:'Mã khu vực',dataIndex:'zoneCode'},{title:'Tên khu vực',dataIndex:'zoneName'},{title:'Mô tả',dataIndex:'description'}]},
 {key:'locations',title:'Vị trí lưu trữ',path:'/master-data/locations',fields:[
  {name:'zoneId',label:'Khu vực',required:true,type:'select'},{name:'locationCode',label:'Mã vị trí',required:true},{name:'description',label:'Mô tả'},{name:'maxWeight',label:'Tải trọng tối đa (kg)',type:'number',min:0},{name:'maxVolume',label:'Thể tích tối đa (m³)',type:'number',min:0}],
  columns:[{title:'Kho',dataIndex:'warehouseCode'},{title:'Khu vực',dataIndex:'zoneCode'},{title:'Mã vị trí',dataIndex:'locationCode'},{title:'Tải trọng (kg)',dataIndex:'maxWeight'},{title:'Thể tích (m³)',dataIndex:'maxVolume'}]}
]
export default function MasterDataPage({client}:{client:AxiosInstance}){
 const {message}=App.useApp()
 const [active,setActive]=useState('warehouses')
 const [data,setData]=useState<Record<string,RecordRow[]>>({})
 const [warehouses,setWarehouses]=useState<RecordRow[]>([])
 const [zones,setZones]=useState<RecordRow[]>([])
 const [loading,setLoading]=useState(false)
 const [editing,setEditing]=useState<RecordRow|null>(null)
 const [modalOpen,setModalOpen]=useState(false)
 const [form]=Form.useForm()
 const current=resources.find(x=>x.key===active)!
 const load=useCallback(async()=>{
  setLoading(true)
  try{
   const [wh,z,customers,loc]=await Promise.all([
    client.get('/master-data/warehouses'),client.get('/master-data/zones'),
    client.get('/master-data/customers'),client.get('/master-data/locations')])
   setWarehouses(wh.data);setZones(z.data)
   setData({warehouses:wh.data,zones:z.data,customers:customers.data,locations:loc.data})
  }catch(e){message.error(axios.isAxiosError(e)?String((e.response?.data as {message?:string})?.message??'Không tải được danh mục kho'):'Không tải được danh mục kho')}
  finally{setLoading(false)}
 },[client,message])
 useEffect(()=>{void load()},[load])
 const openCreate=()=>{setEditing(null);form.resetFields();setModalOpen(true)}
 const openEdit=(row:RecordRow)=>{setEditing(row);form.setFieldsValue({...row,isActive:row.isActive??true});setModalOpen(true)}
 const save=async()=>{
  try{
   const values=await form.validateFields()
   const payload=editing?{...values,isActive:values.isActive??editing.isActive??true}:values
   await client.request({url:editing?`${current.path}/${editing.id}`:current.path,method:editing?'PUT':'POST',data:payload})
   message.success(editing?'Đã cập nhật dữ liệu':'Đã tạo dữ liệu mới');setModalOpen(false);await load()
  }catch(e){if(axios.isAxiosError(e))message.error(String((e.response?.data as {message?:string})?.message??'Không thể lưu dữ liệu'))}
 }
 const remove=async(id:string)=>{try{await client.delete(`${current.path}/${id}`);message.success('Đã xóa dữ liệu');await load()}catch(e){message.error(axios.isAxiosError(e)?String((e.response?.data as {message?:string})?.message??'Không thể xóa dữ liệu'):'Không thể xóa dữ liệu')}}
 const columns:ColumnsType<RecordRow>=[
  ...current.columns.map(c=>({title:c.title,dataIndex:c.dataIndex,key:c.dataIndex,render:(v:unknown,row:RecordRow)=>c.dataIndex==='isActive'?<Tag color={v?'green':'default'}>{v?'Hoạt động':'Ngừng'}</Tag>:String(v??'—')})),
  {title:'Trạng thái',dataIndex:'isActive',key:'isActive',render:v=><Tag color={v?'green':'default'}>{v?'Hoạt động':'Ngừng'}</Tag>},
  {title:'Thao tác',key:'actions',fixed:'right',width:130,render:(_,row)=><Space><Button type="text" icon={<EditOutlined/>} onClick={()=>openEdit(row)}/><Popconfirm title="Xóa bản ghi này?" description="Nếu đã phát sinh nghiệp vụ, hệ thống sẽ từ chối xóa." onConfirm={()=>void remove(row.id)}><Button danger type="text" icon={<DeleteOutlined/>}/></Popconfirm></Space>}
 ]
 const renderField=(f:Field)=>{
  if(f.type==='number')return <InputNumber min={f.min??0} style={{width:'100%'}}/>
  if(f.type==='textarea')return <Input.TextArea rows={3}/>
  if(f.type==='switch')return <Switch/>
  if(f.type==='select'){
   const options=f.name==='warehouseId'?warehouses.map(x=>({label:String(x.warehouseName),value:String(x.id)})):zones.map(x=>({label:`${x.warehouseCode} / ${x.zoneCode} – ${x.zoneName}`,value:String(x.id)}))
   return <Select showSearch optionFilterProp="label" options={options} placeholder="Chọn dữ liệu"/>
  }
  return <Input/>
 }
 return <div>
  <div style={{display:'flex',justifyContent:'space-between',alignItems:'center',gap:12,flexWrap:'wrap',marginBottom:16}}>
   <div><Typography.Title level={4} style={{margin:0}}>Danh mục kho</Typography.Title><Typography.Text type="secondary">Quản lý khách hàng, kho, khu vực và vị trí lưu trữ</Typography.Text></div>
   <Space><Button icon={<ReloadOutlined/>} onClick={()=>void load()}>Làm mới</Button><Button type="primary" icon={<PlusOutlined/>} onClick={openCreate}>Thêm mới</Button></Space>
  </div>
  <Tabs activeKey={active} onChange={key=>setActive(key)} items={resources.map(r=>({key:r.key,label:r.title}))}/>
  <Table rowKey="id" columns={columns} dataSource={data[active]??[]} loading={loading} scroll={{x:900}} pagination={{pageSize:10,showSizeChanger:true,showTotal:t=>`Tổng ${t} bản ghi`}}/>
  <Modal title={editing?'Cập nhật':'Thêm'} open={modalOpen} onCancel={()=>setModalOpen(false)} onOk={()=>void save()} okText="Lưu" cancelText="Hủy" destroyOnHidden>
   <Form form={form} layout="vertical" preserve={false}>
    {current.fields.map(f=><Form.Item key={f.name} name={f.name} label={f.label} rules={f.required?[{required:true,message:`Vui lòng nhập ${f.label.toLowerCase()}`}]:[]}><>{renderField(f)}</></Form.Item>)}
    {editing&&<Form.Item name="isActive" label="Đang hoạt động" valuePropName="checked" initialValue={true}><Switch/></Form.Item>}
   </Form>
  </Modal>
 </div>
}

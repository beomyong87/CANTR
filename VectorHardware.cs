using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using vxlapi_NET;

namespace CANTR
{
    public class VectorHardware
    {
        private XLDriver _xlDriver = new XLDriver();
        private int _portHandle = -1;
        private UInt64 _accessMask = 0;
        private int _eventHandle = -1;
        private CancellationTokenSource _rxCts;

        public bool InitializeAndOpen(int channelIndex, uint baudrate = 500000)
        {
            if (_xlDriver.XL_OpenDriver() != XLDefine.XL_Status.XL_SUCCESS) return false;

            XLClass.xl_driver_config config = new XLClass.xl_driver_config();
            _xlDriver.XL_GetDriverConfig(ref config);

            _accessMask = config.channel[channelIndex].channelMask;
            UInt64 permissionMask = _accessMask;

            if (_xlDriver.XL_OpenPort(ref _portHandle, "FastCanTool", _accessMask, ref permissionMask, 256, XLDefine.XL_InterfaceVersion.XL_INTERFACE_VERSION, XLDefine.XL_BusTypes.XL_BUS_TYPE_CAN) != XLDefine.XL_Status.XL_SUCCESS) return false;

            _xlDriver.XL_CanSetChannelBitrate(_portHandle, _accessMask, baudrate);
            _xlDriver.XL_SetNotification(_portHandle, ref _eventHandle, 1);

            return _xlDriver.XL_ActivateChannel(_portHandle, _accessMask, XLDefine.XL_BusTypes.XL_BUS_TYPE_CAN, XLDefine.XL_AC_Flags.XL_ACTIVATE_NONE) == XLDefine.XL_Status.XL_SUCCESS;
        }

        public void StartReceiving(int channelNum, Action<CanMessage> onMessageReceived)
        {
            _rxCts = new CancellationTokenSource();
            Task.Run(() =>
            {
                EventWaitHandle waitHandle = new EventWaitHandle(false, EventResetMode.AutoReset);
                waitHandle.SafeWaitHandle = new Microsoft.Win32.SafeHandles.SafeWaitHandle(new IntPtr(_eventHandle), false);

                while (!_rxCts.Token.IsCancellationRequested)
                {
                    if (waitHandle.WaitOne(100)) ReadHardwareBuffer(channelNum, onMessageReceived);
                }
            });
        }

        private void ReadHardwareBuffer(int channelNum, Action<CanMessage> onMessageReceived)
        {
            XLDefine.XL_Status status = XLDefine.XL_Status.XL_SUCCESS;
            while (status != XLDefine.XL_Status.XL_ERR_QUEUE_IS_EMPTY)
            {
                int eventCount = 1;
                List<XLClass.xl_event> eventList = new List<XLClass.xl_event>();
                status = _xlDriver.XL_Receive(_portHandle, eventCount, ref eventList);

                if (status == XLDefine.XL_Status.XL_SUCCESS && eventList != null)
                {
                    foreach (var xlEvent in eventList)
                    {
                        if (xlEvent.tag == XLDefine.XL_EventTags.XL_RECEIVE_MSG)
                        {
                            uint id = xlEvent.tagData.can_Msg.id & 0x1FFFFFFF;
                            CanMessage msg = new CanMessage(channelNum, "RX", id, "", xlEvent.tagData.can_Msg.dlc, xlEvent.tagData.can_Msg.data);
                            onMessageReceived?.Invoke(msg);
                        }
                    }
                }
            }
        }

        // ==========================================
        // ★ 최신 Vector API 규격이 반영된 하드웨어 송신 기능 ★
        // ==========================================
        public bool Transmit(uint id, byte[] data, int dlc)
        {
            // 하드웨어가 연결 안 된 가상(Simulation) 모드면 무시
            if (_portHandle == -1) return false;

            // 1. 최신 API 전용: 개수(1개)를 지정하여 컬렉션 객체 생성
            XLClass.xl_event_collection txCollection = new XLClass.xl_event_collection(1);

            // 2. 컬렉션 내부 배열의 첫 번째[0] 인덱스에 송신할 데이터 세팅
            txCollection.xlEvent[0].tag = XLDefine.XL_EventTags.XL_TRANSMIT_MSG;
            txCollection.xlEvent[0].tagData.can_Msg.id = id;
            txCollection.xlEvent[0].tagData.can_Msg.dlc = (ushort)dlc;

            for (int i = 0; i < dlc && i < 8; i++)
            {
                txCollection.xlEvent[0].tagData.can_Msg.data[i] = data[i];
            }

            // 3. 인자 4개가 아니라 딱 3개만 넘깁니다! (핸들, 마스크, 컬렉션객체)
            XLDefine.XL_Status status = _xlDriver.XL_CanTransmit(_portHandle, _accessMask, txCollection);

            return status == XLDefine.XL_Status.XL_SUCCESS;
        }

        public void Close()
        {
            _rxCts?.Cancel();
            if (_portHandle != -1)
            {
                _xlDriver.XL_DeactivateChannel(_portHandle, _accessMask);
                _xlDriver.XL_ClosePort(_portHandle);
                _xlDriver.XL_CloseDriver();
                _portHandle = -1;
            }
        }
    }
}
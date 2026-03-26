using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace CANTR
{
    public partial class IgWindow : Window
    {
        private VectorHardware[] _hwList;
        private CanChannelConfig[] _configs;
        private ConcurrentQueue<CanMessage> _txQueue;
        private CancellationTokenSource _txCts;
        private TextBox[] _dataBoxes;

        public IgWindow(VectorHardware[] hwList, CanChannelConfig[] configs, ConcurrentQueue<CanMessage> txQueue)
        {
            InitializeComponent();
            _hwList = hwList;
            _configs = configs;
            _txQueue = txQueue;

            // 배열로 묶어서 관리하기 편하게 세팅
            _dataBoxes = new TextBox[] { TxtB0, TxtB1, TxtB2, TxtB3, TxtB4, TxtB5, TxtB6, TxtB7 };
        }

        // 사용자가 DLC를 바꾸면 안 쓰는 칸을 회색으로 막아버림 (디테일 챙기기!)
        private void CmbDlc_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dataBoxes == null) return;
            int dlc = CmbDlc.SelectedIndex;
            for (int i = 0; i < 8; i++)
            {
                _dataBoxes[i].IsEnabled = (i < dlc);
                if (i >= dlc) _dataBoxes[i].Text = "";
                else if (string.IsNullOrEmpty(_dataBoxes[i].Text)) _dataBoxes[i].Text = "00";
            }
        }

        // ★ 방탄(Bulletproof) 파싱 함수: 에러 나면 무조건 0 반환 ★
        private byte SafeParseHex(string hexString)
        {
            if (string.IsNullOrWhiteSpace(hexString)) return 0;
            try
            {
                return Convert.ToByte(hexString, 16);
            }
            catch
            {
                // 글자가 이상하면 뻗지 않고 00으로 강제 처리
                return 0;
            }
        }

        private void BtnSend_Click(object sender, RoutedEventArgs e)
        {
            if (BtnSend.IsChecked == true)
            {
                int chIndex = CmbChannel.SelectedIndex;
                if (!_configs[chIndex].IsEnabled)
                {
                    MessageBox.Show($"CH {chIndex + 1}은(는) 하드웨어 셋업에서 꺼져있습니다.", "전송 불가");
                    BtnSend.IsChecked = false;
                    return;
                }

                // ID 파싱 (에러 나면 0으로)
                uint id = 0;
                try { id = Convert.ToUInt32(TxtId.Text, 16); } catch { id = 0; }

                int dlc = CmbDlc.SelectedIndex;
                int cycleMs = int.TryParse(TxtCycle.Text, out int c) ? c : 100;
                if (cycleMs <= 0) cycleMs = 10; // 최소 주기 방어

                // 8바이트 배열에 안전하게 데이터 채우기
                byte[] data = new byte[8];
                for (int i = 0; i < dlc; i++)
                {
                    data[i] = SafeParseHex(_dataBoxes[i].Text);
                }

                BtnSend.Content = "⏹ 중지";
                BtnSend.Foreground = System.Windows.Media.Brushes.Red;
                BtnSend.Background = System.Windows.Media.Brushes.LightPink;

                _txCts = new CancellationTokenSource();
                CancellationToken token = _txCts.Token;

                Task.Run(async () =>
                {
                    while (!token.IsCancellationRequested)
                    {
                        _hwList[chIndex].Transmit(id, data, dlc);

                        CanMessage txMsg = new CanMessage(chIndex + 1, "TX", id, "IG_Send", dlc, data);
                        _txQueue.Enqueue(txMsg);

                        await Task.Delay(cycleMs, token);
                    }
                }, token);
            }
            else
            {
                BtnSend.Content = "▶ 시작";
                BtnSend.Foreground = System.Windows.Media.Brushes.Black;
                BtnSend.Background = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#FF90EE90"));
                _txCts?.Cancel();
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            _txCts?.Cancel();
            base.OnClosed(e);
        }
    }
}
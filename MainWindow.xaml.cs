using System;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;

namespace CANTR
{
    public partial class MainWindow : Window
    {
        private VectorHardware[] _hwList = new VectorHardware[3];
        private CanChannelConfig[] _configs = new CanChannelConfig[3];
        private ConcurrentQueue<CanMessage> _txQueue = new ConcurrentQueue<CanMessage>();
        private ObservableCollection<CanMessage> _traceList = new ObservableCollection<CanMessage>();
        private DispatcherTimer _uiTimer;

        public MainWindow()
        {
            InitializeComponent();
            TraceGrid.ItemsSource = _traceList;

            for (int i = 0; i < 3; i++)
            {
                _hwList[i] = new VectorHardware();
                _configs[i] = new CanChannelConfig { IsEnabled = true, Bitrate = 500000 };
            }

            _uiTimer = new DispatcherTimer();
            _uiTimer.Interval = TimeSpan.FromMilliseconds(50);
            _uiTimer.Tick += (s, e) => {
                while (_txQueue.TryDequeue(out var msg))
                {
                    _traceList.Insert(0, msg);
                    if (_traceList.Count > 1000) _traceList.RemoveAt(1000);
                }
            };
            _uiTimer.Start();
        }

        private void BtnConnect_Click(object sender, RoutedEventArgs e)
        {
            StatusText.Text = "Connected (Vector XL)";
            StatusText.Foreground = System.Windows.Media.Brushes.Green;
        }

        private void BtnIg_Click(object sender, RoutedEventArgs e)
        {
            IgWindow ig = new IgWindow(_hwList, _configs, _txQueue);
            ig.Show();
        }

        // --- DBC 로드 및 트리뷰 제어 ---
        private void BtnLoadDbc_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog();
            dlg.Filter = "DBC Files (*.dbc)|*.dbc";
            if (dlg.ShowDialog() == true)
            {
                MessageBox.Show($"{dlg.FileName} 파일을 로드합니다. (파서 구현 예정)");
                // TODO: DbcParser 호출 및 DbcTree.ItemsSource 업데이트
            }
        }

        private void DbcTree_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            // 트리에서 메시지 더블클릭 시 Signal IG 창 띄우기 예정
        }
    }
}
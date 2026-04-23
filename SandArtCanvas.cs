using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace SandArtCanvasLibrary
{
    public class SandArtCanvas : Control
    {
        private byte[,] _state;
        private PeriodicTimer _timer;
        private readonly uint[] _colorMap = { 0xFF000000, 0xFFFFD700 };
        private bool _isMouseDown;
        private Point _mouseLocation;
        private int _radius;
        public SandArtCanvas()
        {
            DoubleBuffered = true;
            BackColor = Color.Black;
            Width = 200;
            Height = 200;
            _state = new byte[Width, Height];
            _timer = new PeriodicTimer(TimeSpan.FromMilliseconds(33));
            _isMouseDown = false;
            _mouseLocation = new Point(0, 0);
            _radius = 7;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (!DesignMode)
            {
                StartSimulation();
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);

            _state = new byte[Height, Width];
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            Focus();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            _isMouseDown = true;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _isMouseDown = false;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            _mouseLocation = e.Location;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            e.Graphics.Clear(BackColor);

            Bitmap bitmap = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);

            Rectangle rect = new Rectangle(0, 0, Width, Height);
            BitmapData bitmapData = bitmap.LockBits(rect, ImageLockMode.WriteOnly, bitmap.PixelFormat);

            unsafe
            {
                uint* dataPtr = (uint*)bitmapData.Scan0;
                fixed (byte* statePtr = _state)
                {
                    for (int i = 0; i < Width * Height; i++)
                    {
                        dataPtr[i] = _colorMap[statePtr[i]];
                    }
                }

            }

            bitmap.UnlockBits(bitmapData);
            e.Graphics.DrawImage(bitmap, 0, 0);
            bitmap.Dispose();
        }

        async private void StartSimulation()
        {
            while (await _timer.WaitForNextTickAsync())
            {
                if (_isMouseDown)
                {
                    PlaceSand();
                }
                UpdateState();

                Invalidate();
                Update();
            }
        }

        private void UpdateState()
        {
            Random rnd = new Random();
            for (int r = Height - 2 - 2; r >= 0; r--)
            {
                for (int c = 0; c < Width; c++)
                {
                    if (_state[r, c] == 0)
                    {
                        continue;
                    }
                    if (_state[r + 1, c] == 0)
                    {
                        _state[r + 1, c] = _state[r, c];
                        _state[r, c] = 0;
                    }
                    else if (c > 0 && c < Width - 1 && _state[r + 1, c + 1] == 0 && _state[r + 1, c - 1] == 0)
                    {
                        int choice = rnd.Next(0, 2);
                        if (choice == 0)
                        {
                            _state[r + 1, c - 1] = _state[r, c];
                        }
                        else
                        {
                            _state[r + 1, c + 1] = _state[r, c];
                        }
                        _state[r, c] = 0;
                    }
                    else if (c > 0 && _state[r + 1, c - 1] == 0)
                    {
                        _state[r + 1, c - 1] = _state[r, c];
                        _state[r, c] = 0;
                    }
                    else if (c < Width - 1 && _state[r + 1, c + 1] == 0)
                    {
                        _state[r + 1, c - 1] = _state[r, c];
                        _state[r, c] = 0;
                    }
                }
            }
        }

        private void PlaceSand()
        {
        
            if (!ClientRectangle.Contains(_mouseLocation))
            {
                return;
            }
            if (_radius == 0)
            {
                _state[_mouseLocation.Y, _mouseLocation.X] = 1;
                return;
            }
            Random rnd = new Random();
            for (int dy = -_radius; dy <= _radius; dy++)
            {
                for(int dx = -_radius; dx <= _radius; dx++)
                {
                    int x = _mouseLocation.X + dx;
                    int y = _mouseLocation.Y + dy;
                    if (ClientRectangle.Contains(x, y) && rnd.Next(100) > 80 && (Math.Pow(dx, 2) + Math.Pow(dy, 2) <= Math.Pow(_radius, 2)))
                    {
                        _state[y, x] = 1;
                    }
                }
            }
        }
    }
}

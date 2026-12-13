using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Netplait.Forms
{
    public class PackageManager : Form
    {
        private readonly TextBox interpreterPath;
        private readonly TextBox packageName;
        private readonly Button installButton;
        private readonly RichTextBox output;
        private readonly Label status;
        private Process installProcess;
        private volatile bool closing;

        public PackageManager()
        {
            Text = "Python Package Manager";
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new System.Drawing.Size(560, 360);
            Size = new System.Drawing.Size(680, 460);

            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.Padding = new Padding(10);
            layout.ColumnCount = 1;
            layout.RowCount = 4;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));

            Panel interpreterPanel = new Panel();
            interpreterPanel.Dock = DockStyle.Fill;
            Label interpreterLabel = new Label();
            interpreterLabel.Text = "Python interpreter";
            interpreterLabel.Location = new System.Drawing.Point(0, 0);
            interpreterLabel.AutoSize = true;
            interpreterPath = new TextBox();
            interpreterPath.Location = new System.Drawing.Point(0, 23);
            interpreterPath.Text = Properties.Settings.Default.PythonPath;
            Button browseButton = new Button();
            browseButton.Text = "...";
            browseButton.Width = 32;
            browseButton.Top = 22;
            browseButton.Click += new EventHandler(BrowseInterpreter);
            interpreterPanel.Resize += delegate
            {
                browseButton.Left = interpreterPanel.ClientSize.Width - browseButton.Width;
                interpreterPath.Width = Math.Max(0, browseButton.Left - interpreterPath.Left - 4);
            };
            interpreterPanel.Controls.Add(interpreterLabel);
            interpreterPanel.Controls.Add(interpreterPath);
            interpreterPanel.Controls.Add(browseButton);

            Panel installPanel = new Panel();
            installPanel.Dock = DockStyle.Fill;
            Label packageLabel = new Label();
            packageLabel.Text = "Package";
            packageLabel.Location = new System.Drawing.Point(0, 0);
            packageLabel.AutoSize = true;
            packageName = new TextBox();
            packageName.Location = new System.Drawing.Point(0, 23);
            installButton = new Button();
            installButton.Text = "Install";
            installButton.Top = 21;
            installButton.Width = 80;
            installButton.Click += new EventHandler(InstallPackage);
            installPanel.Resize += delegate
            {
                installButton.Left = installPanel.ClientSize.Width - installButton.Width;
                packageName.Width = Math.Max(0, installButton.Left - packageName.Left - 6);
            };
            installPanel.Controls.Add(packageLabel);
            installPanel.Controls.Add(packageName);
            installPanel.Controls.Add(installButton);

            output = new RichTextBox();
            output.Dock = DockStyle.Fill;
            output.ReadOnly = true;
            output.WordWrap = false;
            output.Font = new System.Drawing.Font("Consolas", 9);

            status = new Label();
            status.Dock = DockStyle.Fill;
            status.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            status.Text = "Enter a package name or requirement to install.";

            layout.Controls.Add(interpreterPanel, 0, 0);
            layout.Controls.Add(installPanel, 0, 1);
            layout.Controls.Add(output, 0, 2);
            layout.Controls.Add(status, 0, 3);
            Controls.Add(layout);

            FormClosing += new FormClosingEventHandler(PackageManager_FormClosing);
            AcceptButton = installButton;
        }

        private void BrowseInterpreter(object sender, EventArgs e)
        {
            OpenFileDialog dialog = new OpenFileDialog();
            dialog.Filter = "Python Interpreter (python.exe)|python.exe|Executable files (*.exe)|*.exe";
            dialog.Title = "Select a Python interpreter";
            if (dialog.ShowDialog(this) == DialogResult.OK)
                interpreterPath.Text = dialog.FileName;
        }

        private void InstallPackage(object sender, EventArgs e)
        {
            if (installProcess != null)
            {
                MessageBox.Show(this, "A package installation is already running.", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string python = interpreterPath.Text.Trim();
            string package = packageName.Text.Trim();
            if (!File.Exists(python) || !String.Equals(Path.GetExtension(python), ".exe", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, "Select a valid Python executable.", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (package.Length == 0 || package[0] == '-' || ContainsWhitespace(package))
            {
                MessageBox.Show(this, "Enter one package name or requirement without spaces or leading options.", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Process process = new Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = python,
                Arguments = "-m pip install " + QuoteArgument(package),
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            process.OutputDataReceived += new DataReceivedEventHandler(InstallOutput);
            process.ErrorDataReceived += new DataReceivedEventHandler(InstallOutput);
            process.EnableRaisingEvents = true;
            process.Exited += new EventHandler(InstallExited);

            output.Clear();
            status.Text = "Installing " + package + " to " + python + "...";
            installButton.Enabled = false;
            try
            {
                if (!process.Start())
                {
                    HandleStartFailure(process, new InvalidOperationException("The Python process did not start."));
                    return;
                }
            }
            catch (Win32Exception ex)
            {
                HandleStartFailure(process, ex);
                return;
            }
            catch (InvalidOperationException ex)
            {
                HandleStartFailure(process, ex);
                return;
            }
            catch (FileNotFoundException ex)
            {
                HandleStartFailure(process, ex);
                return;
            }

            installProcess = process;
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }

        private void HandleStartFailure(Process process, Exception exception)
        {
            installProcess = null;
            installButton.Enabled = true;
            status.Text = "Could not start package installation.";
            process.Dispose();
            MessageBox.Show(this, "Could not start the Python package installer.\n\n" + exception.Message,
                Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private void PackageManager_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (installProcess == null) return;

            DialogResult result = MessageBox.Show(this,
                "A package installation is in progress. Stop it and close the package manager?",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result != DialogResult.Yes)
            {
                e.Cancel = true;
                return;
            }

            Process process = installProcess;
            closing = true;
            try
            {
                if (!process.HasExited)
                    process.Kill();
                process.WaitForExit();
                process.OutputDataReceived -= new DataReceivedEventHandler(InstallOutput);
                process.ErrorDataReceived -= new DataReceivedEventHandler(InstallOutput);
                process.Exited -= new EventHandler(InstallExited);
                installProcess = null;
                process.Dispose();
            }
            catch (Win32Exception ex)
            {
                closing = false;
                e.Cancel = true;
                MessageBox.Show(this, "Could not stop the package installation.\n\n" + ex.Message,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (InvalidOperationException ex)
            {
                closing = false;
                e.Cancel = true;
                MessageBox.Show(this, "Could not stop the package installation.\n\n" + ex.Message,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void InstallOutput(object sender, DataReceivedEventArgs e)
        {
            if (e.Data == null || closing || IsDisposed || Disposing || !IsHandleCreated) return;

            try
            {
                BeginInvoke(new MethodInvoker(delegate
                {
                    if (!IsDisposed)
                        output.AppendText(e.Data + Environment.NewLine);
                }));
            }
            catch (InvalidOperationException)
            {
                if (!IsDisposed && !Disposing) throw;
            }
        }

        private void InstallExited(object sender, EventArgs e)
        {
            if (closing || IsDisposed || Disposing || !IsHandleCreated) return;
            Process process = (Process)sender;
            int exitCode = process.ExitCode;

            try
            {
                BeginInvoke(new MethodInvoker(delegate
                {
                    if (IsDisposed) return;
                    installProcess = null;
                    installButton.Enabled = true;
                    status.Text = exitCode == 0
                        ? "Package installed successfully."
                        : "Package installation failed (exit code " + exitCode + ").";
                    process.Dispose();
                }));
            }
            catch (InvalidOperationException)
            {
                if (!IsDisposed && !Disposing) throw;
            }
        }

        private static bool ContainsWhitespace(string value)
        {
            foreach (char character in value)
            {
                if (Char.IsWhiteSpace(character)) return true;
            }
            return false;
        }

        private static string QuoteArgument(string value)
        {
            StringBuilder result = new StringBuilder();
            result.Append('"');
            int backslashes = 0;
            foreach (char character in value)
            {
                if (character == '\\')
                {
                    backslashes++;
                }
                else if (character == '"')
                {
                    result.Append('\\', backslashes * 2 + 1);
                    result.Append(character);
                    backslashes = 0;
                }
                else
                {
                    result.Append('\\', backslashes);
                    result.Append(character);
                    backslashes = 0;
                }
            }
            result.Append('\\', backslashes * 2);
            result.Append('"');
            return result.ToString();
        }
    }
}

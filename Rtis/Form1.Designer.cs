namespace Rtis
{
    partial class Form1
    {
        /// <summary>
        /// 필수 디자이너 변수입니다.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// 사용 중인 모든 리소스를 정리합니다.
        /// </summary>
        /// <param name="disposing">관리되는 리소스를 삭제해야 하면 true이고, 그렇지 않으면 false입니다.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form 디자이너에서 생성한 코드

        /// <summary>
        /// 디자이너 지원에 필요한 메서드입니다. 
        /// 이 메서드의 내용을 코드 편집기로 수정하지 마세요.
        /// </summary>
        private void InitializeComponent()
        {
            this.lboxLog = new System.Windows.Forms.ListBox();
            this.btnExit = new System.Windows.Forms.Button();
            this.groupBox4 = new System.Windows.Forms.GroupBox();
            this.button1 = new System.Windows.Forms.Button();
            this.btnT100_3001_02 = new System.Windows.Forms.Button();
            this.groupBox1 = new System.Windows.Forms.GroupBox();
            this.btnSaveConMixerDetailInfoSuperPrint = new System.Windows.Forms.Button();
            this.btnSaveConMixerDetailInfo = new System.Windows.Forms.Button();
            this.btnSaveConMixerLocationInfo = new System.Windows.Forms.Button();
            this.btnSaveDailyConInfo = new System.Windows.Forms.Button();
            this.groupBox8 = new System.Windows.Forms.GroupBox();
            this.btnSchStart = new System.Windows.Forms.Button();
            this.btnSchStop = new System.Windows.Forms.Button();
            this.btnSchStandby = new System.Windows.Forms.Button();
            this.groupBox4.SuspendLayout();
            this.groupBox1.SuspendLayout();
            this.groupBox8.SuspendLayout();
            this.SuspendLayout();
            // 
            // lboxLog
            // 
            this.lboxLog.FormattingEnabled = true;
            this.lboxLog.ItemHeight = 12;
            this.lboxLog.Location = new System.Drawing.Point(12, 79);
            this.lboxLog.Name = "lboxLog";
            this.lboxLog.Size = new System.Drawing.Size(655, 256);
            this.lboxLog.TabIndex = 26;
            // 
            // btnExit
            // 
            this.btnExit.Location = new System.Drawing.Point(573, 359);
            this.btnExit.Name = "btnExit";
            this.btnExit.Size = new System.Drawing.Size(94, 32);
            this.btnExit.TabIndex = 25;
            this.btnExit.Text = "Exit";
            this.btnExit.UseVisualStyleBackColor = true;
            this.btnExit.Click += new System.EventHandler(this.btnExit_Click);
            // 
            // groupBox4
            // 
            this.groupBox4.Controls.Add(this.button1);
            this.groupBox4.Controls.Add(this.btnT100_3001_02);
            this.groupBox4.Location = new System.Drawing.Point(27, -116);
            this.groupBox4.Name = "groupBox4";
            this.groupBox4.Size = new System.Drawing.Size(239, 53);
            this.groupBox4.TabIndex = 24;
            this.groupBox4.TabStop = false;
            this.groupBox4.Text = "공통";
            // 
            // button1
            // 
            this.button1.Location = new System.Drawing.Point(25, 15);
            this.button1.Name = "button1";
            this.button1.Size = new System.Drawing.Size(94, 32);
            this.button1.TabIndex = 7;
            this.button1.Text = "T100_3001_00";
            this.button1.UseVisualStyleBackColor = true;
            // 
            // btnT100_3001_02
            // 
            this.btnT100_3001_02.Location = new System.Drawing.Point(125, 15);
            this.btnT100_3001_02.Name = "btnT100_3001_02";
            this.btnT100_3001_02.Size = new System.Drawing.Size(94, 32);
            this.btnT100_3001_02.TabIndex = 5;
            this.btnT100_3001_02.Text = "T100_3001_02";
            this.btnT100_3001_02.UseVisualStyleBackColor = true;
            // 
            // groupBox1
            // 
            this.groupBox1.Controls.Add(this.btnSaveConMixerDetailInfoSuperPrint);
            this.groupBox1.Controls.Add(this.btnSaveConMixerDetailInfo);
            this.groupBox1.Controls.Add(this.btnSaveConMixerLocationInfo);
            this.groupBox1.Controls.Add(this.btnSaveDailyConInfo);
            this.groupBox1.Location = new System.Drawing.Point(12, 12);
            this.groupBox1.Name = "groupBox1";
            this.groupBox1.Size = new System.Drawing.Size(655, 61);
            this.groupBox1.TabIndex = 27;
            this.groupBox1.TabStop = false;
            this.groupBox1.Text = "레미콘출하정보";
            // 
            // btnSaveConMixerDetailInfoSuperPrint
            // 
            this.btnSaveConMixerDetailInfoSuperPrint.Location = new System.Drawing.Point(376, 19);
            this.btnSaveConMixerDetailInfoSuperPrint.Name = "btnSaveConMixerDetailInfoSuperPrint";
            this.btnSaveConMixerDetailInfoSuperPrint.Size = new System.Drawing.Size(166, 32);
            this.btnSaveConMixerDetailInfoSuperPrint.TabIndex = 10;
            this.btnSaveConMixerDetailInfoSuperPrint.Text = "차량별 SuperPrint 출하정보";
            this.btnSaveConMixerDetailInfoSuperPrint.UseVisualStyleBackColor = true;
            this.btnSaveConMixerDetailInfoSuperPrint.Click += new System.EventHandler(this.btnSaveConMixerDetailInfoSuperPrint_Click);
            // 
            // btnSaveConMixerDetailInfo
            // 
            this.btnSaveConMixerDetailInfo.Location = new System.Drawing.Point(251, 19);
            this.btnSaveConMixerDetailInfo.Name = "btnSaveConMixerDetailInfo";
            this.btnSaveConMixerDetailInfo.Size = new System.Drawing.Size(106, 32);
            this.btnSaveConMixerDetailInfo.TabIndex = 9;
            this.btnSaveConMixerDetailInfo.Text = "차량별 출하정보";
            this.btnSaveConMixerDetailInfo.UseVisualStyleBackColor = true;
            this.btnSaveConMixerDetailInfo.Click += new System.EventHandler(this.btnSaveConMixerDetailInfo_Click);
            // 
            // btnSaveConMixerLocationInfo
            // 
            this.btnSaveConMixerLocationInfo.Location = new System.Drawing.Point(140, 19);
            this.btnSaveConMixerLocationInfo.Name = "btnSaveConMixerLocationInfo";
            this.btnSaveConMixerLocationInfo.Size = new System.Drawing.Size(94, 32);
            this.btnSaveConMixerLocationInfo.TabIndex = 8;
            this.btnSaveConMixerLocationInfo.Text = "차량 위치정보";
            this.btnSaveConMixerLocationInfo.UseVisualStyleBackColor = true;
            this.btnSaveConMixerLocationInfo.Click += new System.EventHandler(this.btnSaveConMixerLocationInfo_Click);
            // 
            // btnSaveDailyConInfo
            // 
            this.btnSaveDailyConInfo.Location = new System.Drawing.Point(25, 19);
            this.btnSaveDailyConInfo.Name = "btnSaveDailyConInfo";
            this.btnSaveDailyConInfo.Size = new System.Drawing.Size(94, 32);
            this.btnSaveDailyConInfo.TabIndex = 7;
            this.btnSaveDailyConInfo.Text = "당일 타설량";
            this.btnSaveDailyConInfo.UseVisualStyleBackColor = true;
            this.btnSaveDailyConInfo.Click += new System.EventHandler(this.btnSaveDailyConInfo_Click);
            // 
            // groupBox8
            // 
            this.groupBox8.Controls.Add(this.btnSchStart);
            this.groupBox8.Controls.Add(this.btnSchStop);
            this.groupBox8.Controls.Add(this.btnSchStandby);
            this.groupBox8.Location = new System.Drawing.Point(12, 341);
            this.groupBox8.Name = "groupBox8";
            this.groupBox8.Size = new System.Drawing.Size(345, 59);
            this.groupBox8.TabIndex = 28;
            this.groupBox8.TabStop = false;
            this.groupBox8.Text = "OpenAPI 스케쥴러";
            // 
            // btnSchStart
            // 
            this.btnSchStart.Location = new System.Drawing.Point(25, 18);
            this.btnSchStart.Name = "btnSchStart";
            this.btnSchStart.Size = new System.Drawing.Size(94, 32);
            this.btnSchStart.TabIndex = 21;
            this.btnSchStart.Text = "▶";
            this.btnSchStart.UseVisualStyleBackColor = true;
            this.btnSchStart.Click += new System.EventHandler(this.btnSchStart_Click);
            // 
            // btnSchStop
            // 
            this.btnSchStop.Location = new System.Drawing.Point(225, 18);
            this.btnSchStop.Name = "btnSchStop";
            this.btnSchStop.Size = new System.Drawing.Size(94, 32);
            this.btnSchStop.TabIndex = 20;
            this.btnSchStop.Text = "■";
            this.btnSchStop.UseVisualStyleBackColor = true;
            this.btnSchStop.Click += new System.EventHandler(this.btnSchStop_Click);
            // 
            // btnSchStandby
            // 
            this.btnSchStandby.Location = new System.Drawing.Point(125, 18);
            this.btnSchStandby.Name = "btnSchStandby";
            this.btnSchStandby.Size = new System.Drawing.Size(94, 32);
            this.btnSchStandby.TabIndex = 22;
            this.btnSchStandby.Text = "∥";
            this.btnSchStandby.UseVisualStyleBackColor = true;
            this.btnSchStandby.Click += new System.EventHandler(this.btnSchStandby_Click);
            // 
            // Form1
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(679, 410);
            this.Controls.Add(this.groupBox8);
            this.Controls.Add(this.groupBox1);
            this.Controls.Add(this.lboxLog);
            this.Controls.Add(this.btnExit);
            this.Controls.Add(this.groupBox4);
            this.Name = "Form1";
            this.Text = "GS건설 현장관리시스템(Rtis) 연계";
            this.Load += new System.EventHandler(this.Form1_Load);
            this.groupBox4.ResumeLayout(false);
            this.groupBox1.ResumeLayout(false);
            this.groupBox8.ResumeLayout(false);
            this.ResumeLayout(false);

        }

        #endregion

        public System.Windows.Forms.ListBox lboxLog;
        private System.Windows.Forms.Button btnExit;
        private System.Windows.Forms.GroupBox groupBox4;
        private System.Windows.Forms.Button button1;
        private System.Windows.Forms.Button btnT100_3001_02;
        private System.Windows.Forms.GroupBox groupBox1;
        private System.Windows.Forms.Button btnSaveDailyConInfo;
        private System.Windows.Forms.GroupBox groupBox8;
        private System.Windows.Forms.Button btnSchStart;
        private System.Windows.Forms.Button btnSchStop;
        private System.Windows.Forms.Button btnSchStandby;
        private System.Windows.Forms.Button btnSaveConMixerLocationInfo;
        private System.Windows.Forms.Button btnSaveConMixerDetailInfo;
        private System.Windows.Forms.Button btnSaveConMixerDetailInfoSuperPrint;
    }
}


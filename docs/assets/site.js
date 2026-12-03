window.SITE = {
  title: "Contents",
  home: { t: "Trang chủ", h: "index.html" },
  pages: [
    { t: "Phần cứng", h: "hardware/hardware.html", c: [
      { t: "Camera", h: "hardware/camera.html", c: [
        { t: "Camera 1 · Chụp line-scan", h: "hardware/camera_1_line_scan.html" },
        { t: "Camera 2 · Trigger dòng và khung", h: "hardware/camera_2_trigger.html" },
        { t: "Camera 3 · Tỉ lệ ảnh, phơi sáng và ánh sáng", h: "hardware/camera_3_scale_exposure.html" },
        { t: "Camera 4 · Ngõ vào I/O", h: "hardware/camera_4_io.html" },
        { t: "Camera 5 · Kết nối mạng GigE", h: "hardware/camera_5_network.html" },
        { t: "Camera 6 · SDK", h: "hardware/camera_6_sdk.html" }
      ]},
      { t: "Máy servo", h: "hardware/servo.html", c: [
        { t: "Servo 1 · Card EtherCAT", h: "hardware/servo_1_ethercat.html" },
        { t: "Servo 2 · Driver và motor", h: "hardware/servo_2_drive.html" },
        { t: "Servo 3 · I/O và nguồn", h: "hardware/servo_3_io_power.html" },
        { t: "Servo 4 · Phần mềm", h: "hardware/servo_4_software.html" },
        { t: "Servo 5 · Chương trình ServoPci1203", h: "hardware/servo_5_program.html" }
      ]}
    ]},
    { t: "Vision Lab", h: "vision_lab/vision_lab.html", c: [
      { t: "Phần 1 · Teach", h: "vision_lab/teach.html", c: [
        { t: "Teach 1 · Golden và Otsu", h: "vision_lab/teach_1_golden.html" },
        { t: "Teach 2 · Chia vùng", h: "vision_lab/teach_2_regions.html", c: [
          { t: "Teach 2.1 · Gom mảnh thành vùng", h: "vision_lab/teach_2_1_merge.html" },
          { t: "Teach 2.2 · So hai vùng", h: "vision_lab/teach_2_2_compare.html", c: [
            { t: "Teach 2.2.1 · 12 feature và trọng số", h: "vision_lab/teach_2_2_1_features.html" },
            { t: "Teach 2.2.2 · Fourier descriptor", h: "vision_lab/teach_2_2_2_fourier.html" },
            { t: "Teach 2.2.3 · DINOv2", h: "vision_lab/teach_2_2_3_dino.html" }
          ]},
          { t: "Teach 2.3 · Chia nhóm vùng", h: "vision_lab/teach_2_3_group.html" }
        ]},
        { t: "Teach 3 · Căn chỉnh", h: "vision_lab/teach_3_align.html", c: [
          { t: "Teach 3.1 · Anchor và coarse pass", h: "vision_lab/teach_3_1_coarse.html" },
          { t: "Teach 3.2 · Fine pass và fit", h: "vision_lab/teach_3_2_fit.html" },
          { t: "Teach 3.3 · Straighten và warp", h: "vision_lab/teach_3_3_warp.html" }
        ]},
        { t: "Teach 4 · Gộp mực", h: "vision_lab/teach_4_ink.html", c: [
          { t: "Teach 4.1 · InkProb", h: "vision_lab/teach_4_1_inkprob.html" },
          { t: "Teach 4.2 · Ba bản đồ", h: "vision_lab/teach_4_2_maps.html" }
        ]}
      ]},
      { t: "Phần 2 · Inspect", h: "vision_lab/inspect.html", c: [
        { t: "Inspect 1 · Căn chỉnh", h: "vision_lab/inspect_1_alignment.html" },
        { t: "Inspect 2 · So sánh", h: "vision_lab/inspect_2_compare.html" },
        { t: "Inspect 3 · Gọi tên lỗi", h: "vision_lab/inspect_3_naming.html" },
        { t: "Inspect 4 · Kết luận", h: "vision_lab/inspect_4_verdict.html" }
      ]}
    ]}
  ]
};

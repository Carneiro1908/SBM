provider "google" {
  project = var.project_id
  region  = var.region
  zone    = var.zone
}

# ---------------------------------------------------------------------------
# VPC Network and Subnet
# ---------------------------------------------------------------------------
resource "google_compute_network" "sbm_vpc" {
  name                    = "sbm-vpc"
  auto_create_subnetworks = false
}

resource "google_compute_subnetwork" "sbm_subnet" {
  name          = "sbm-subnet"
  ip_cidr_range = "10.50.0.0/24"
  region        = var.region
  network       = google_compute_network.sbm_vpc.id
}

# ---------------------------------------------------------------------------
# Reserved Static Public IPv4 Address
# ---------------------------------------------------------------------------
resource "google_compute_address" "sbm_ip" {
  name   = "app-static-ip"
  region = var.region

  lifecycle {
    prevent_destroy = true
  }
}

# Dedicated private endpoint for the isolated grocery and fruit API VM.
resource "google_compute_address" "grocery_internal_ip" {
  name         = "sbm-grocery-internal-ip"
  address_type = "INTERNAL"
  address      = "10.50.0.250"
  purpose      = "GCE_ENDPOINT"
  region       = var.region
  subnetwork   = google_compute_subnetwork.sbm_subnet.id
}

# ---------------------------------------------------------------------------
# Firewall Rules
# ---------------------------------------------------------------------------
resource "google_compute_firewall" "allow_web" {
  name    = "sbm-allow-web"
  network = google_compute_network.sbm_vpc.name

  allow {
    protocol = "tcp"
    ports    = ["80", "443"]
  }

  source_ranges = ["0.0.0.0/0"]
  target_tags   = ["sbm-web"]
}

resource "google_compute_firewall" "allow_ssh" {
  name    = "sbm-allow-ssh"
  network = google_compute_network.sbm_vpc.name

  allow {
    protocol = "tcp"
    ports    = ["22"]
  }

  # Administrative SSH is available through Google Cloud IAP only.
  source_ranges = ["35.235.240.0/20"]
  target_tags   = ["sbm-ssh"]
}

resource "google_compute_firewall" "allow_grocery_ssh_iap" {
  name    = "sbm-grocery-allow-iap-ssh"
  network = google_compute_network.sbm_vpc.name

  allow {
    protocol = "tcp"
    ports    = ["22"]
  }

  source_ranges = ["35.235.240.0/20"]
  target_tags   = ["sbm-grocery-ssh"]
}

resource "google_compute_firewall" "allow_internal" {
  name    = "sbm-allow-internal"
  network = google_compute_network.sbm_vpc.name

  allow {
    protocol = "icmp"
  }

  allow {
    protocol = "tcp"
    ports    = ["0-65535"]
  }

  allow {
    protocol = "udp"
    ports    = ["0-65535"]
  }

  source_ranges = ["10.50.0.0/24"]
}

# ---------------------------------------------------------------------------
# Dedicated Service Account for the Compute Engine VM
# ---------------------------------------------------------------------------
resource "google_service_account" "sbm_sa" {
  account_id   = "sbm-instance-sa"
  display_name = "SBM Compute Instance Service Account"
}

resource "google_artifact_registry_repository_iam_member" "sbm_instance_artifact_registry_reader" {
  project    = var.project_id
  location   = var.region
  repository = "sbm-repo"
  role       = "roles/artifactregistry.reader"
  member     = "serviceAccount:${google_service_account.sbm_sa.email}"
}

resource "google_project_iam_member" "sbm_instance_vertex_ai_user" {
  project = var.project_id
  role    = "roles/aiplatform.user"
  member  = "serviceAccount:${google_service_account.sbm_sa.email}"
}

# ---------------------------------------------------------------------------
# Preserve the existing VM data when rebuilding the instance
# ---------------------------------------------------------------------------
resource "google_compute_snapshot" "sbm_boot_backup" {
  name        = "app-server-backup"
  source_disk = "projects/${var.project_id}/zones/${var.zone}/disks/${var.instance_name}"
  zone        = var.zone
  labels      = var.labels

  lifecycle {
    prevent_destroy = true
  }
}

resource "google_compute_disk" "sbm_boot" {
  name     = "app-server-rebuild"
  zone     = var.zone
  type     = "pd-standard"
  size     = var.boot_disk_size_gb
  snapshot = google_compute_snapshot.sbm_boot_backup.self_link
  labels   = var.labels

  lifecycle {
    prevent_destroy = true
  }
}

# ---------------------------------------------------------------------------
# Compute Engine Instance (Production VM)
# ---------------------------------------------------------------------------
resource "google_compute_instance" "sbm" {
  name         = var.instance_name
  machine_type = var.machine_type
  zone         = var.zone

  tags = ["sbm-web", "sbm-ssh"]

  boot_disk {
    auto_delete = false
    source      = google_compute_disk.sbm_boot.self_link
  }

  network_interface {
    network    = google_compute_network.sbm_vpc.name
    subnetwork = google_compute_subnetwork.sbm_subnet.name

    access_config {
      nat_ip = google_compute_address.sbm_ip.address
    }
  }

  service_account {
    email  = google_service_account.sbm_sa.email
    scopes = ["cloud-platform"]
  }

  metadata_startup_script = file("${path.module}/startup.sh")

  metadata = {
    ssh-keys               = var.ssh_public_key != "" ? "${var.ssh_user}:${trimspace(var.ssh_public_key)}" : ""
    block-project-ssh-keys = "false"
    enable-oslogin         = "FALSE"
  }

  labels = var.labels

  lifecycle {
    ignore_changes = [
      metadata["ssh-keys"]
    ]
  }
}

# ---------------------------------------------------------------------------
# Dedicated Compute Engine server for grocery stores and greengrocers
# ---------------------------------------------------------------------------
resource "google_compute_disk" "grocery_data" {
  name = "sbm-grocery-data"
  zone = var.zone
  type = "pd-balanced"
  size = 30
  labels = merge(var.labels, {
    service = "grocery"
  })

  lifecycle {
    prevent_destroy = true
  }
}

resource "google_compute_resource_policy" "grocery_daily_snapshots" {
  name   = "sbm-grocery-daily-snapshots"
  region = var.region

  snapshot_schedule_policy {
    schedule {
      daily_schedule {
        days_in_cycle = 1
        start_time    = "04:00"
      }
    }
    retention_policy {
      max_retention_days    = 14
      on_source_disk_delete = "KEEP_AUTO_SNAPSHOTS"
    }
    snapshot_properties {
      storage_locations = [var.region]
    }
  }
}

resource "google_compute_disk_resource_policy_attachment" "grocery_daily_snapshots" {
  name = google_compute_resource_policy.grocery_daily_snapshots.name
  disk = google_compute_disk.grocery_data.name
  zone = var.zone
}

resource "google_compute_resource_policy" "sbm_daily_snapshots" {
  name   = "sbm-app-daily-snapshots"
  region = var.region

  snapshot_schedule_policy {
    schedule {
      daily_schedule {
        days_in_cycle = 1
        start_time    = "03:00"
      }
    }
    retention_policy {
      max_retention_days    = 14
      on_source_disk_delete = "KEEP_AUTO_SNAPSHOTS"
    }
    snapshot_properties {
      storage_locations = [var.region]
    }
  }
}

resource "google_compute_disk_resource_policy_attachment" "sbm_daily_snapshots" {
  name = google_compute_resource_policy.sbm_daily_snapshots.name
  disk = google_compute_disk.sbm_boot.name
  zone = var.zone
}

resource "google_compute_instance" "grocery" {
  name         = "sbm-grocery-server"
  machine_type = "e2-medium"
  zone         = var.zone
  tags         = ["sbm-grocery-ssh", "sbm-grocery"]

  boot_disk {
    initialize_params {
      image = var.boot_disk_image
      size  = 30
      type  = "pd-balanced"
    }
    auto_delete = true
  }

  attached_disk {
    source      = google_compute_disk.grocery_data.self_link
    device_name = "sbm-grocery-data"
    mode        = "READ_WRITE"
  }

  network_interface {
    network    = google_compute_network.sbm_vpc.name
    subnetwork = google_compute_subnetwork.sbm_subnet.name
    network_ip = google_compute_address.grocery_internal_ip.address

    # Outbound access is needed for package updates and Artifact Registry.
    # Firewall rules keep the public interface closed; API traffic stays on the VPC.
    access_config {}
  }

  service_account {
    email  = google_service_account.sbm_sa.email
    scopes = ["cloud-platform"]
  }

  metadata_startup_script = file("${path.module}/grocery-startup.sh")

  metadata = {
    ssh-keys               = var.ssh_public_key != "" ? "${var.ssh_user}:${trimspace(var.ssh_public_key)}" : ""
    block-project-ssh-keys = "false"
    enable-oslogin         = "FALSE"
  }

  labels = merge(var.labels, {
    service = "grocery"
  })

  lifecycle {
    ignore_changes = [metadata["ssh-keys"]]
  }
}

# ---------------------------------------------------------------------------
# Independent public marketing site
# ---------------------------------------------------------------------------
resource "google_service_account" "site" {
  account_id   = "sbm-site-instance-sa"
  display_name = "SBM Public Site VM"
}

resource "google_compute_address" "site_ip" {
  name   = "sbm-site-static-ip"
  region = var.region

  lifecycle {
    prevent_destroy = true
  }
}

resource "google_compute_instance" "site" {
  name         = "marketing-site"
  machine_type = "e2-micro"
  zone         = var.zone
  tags         = ["sbm-web", "sbm-ssh"]

  boot_disk {
    initialize_params {
      image = var.boot_disk_image
      size  = 10
      type  = "pd-standard"
    }
    auto_delete = true
  }

  network_interface {
    network    = google_compute_network.sbm_vpc.name
    subnetwork = google_compute_subnetwork.sbm_subnet.name

    access_config {
      nat_ip = google_compute_address.site_ip.address
    }
  }

  service_account {
    email  = google_service_account.site.email
    scopes = ["cloud-platform"]
  }

  metadata_startup_script = file("${path.module}/site-startup.sh")

  labels = merge(var.labels, {
    service = "marketing-site"
  })
}

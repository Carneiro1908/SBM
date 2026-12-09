variable "project_id" {
  description = "The GCP project ID."
  type        = string
}

variable "region" {
  description = "The GCP region to deploy resources in."
  type        = string
  default     = "europe-west1"
}

variable "zone" {
  description = "The GCP zone for the compute instance."
  type        = string
  default     = "europe-west1-b"
}

variable "instance_name" {
  description = "Name of the GCE instance running SBM."
  type        = string
  default     = "app-server"
}

variable "machine_type" {
  description = "Machine type for the compute instance."
  type        = string
  default     = "e2-medium"
}

variable "boot_disk_size_gb" {
  description = "Boot disk size in GB for the instance."
  type        = number
  default     = 50
}

variable "boot_disk_image" {
  description = "OS Image for the instance."
  type        = string
  default     = "ubuntu-os-cloud/ubuntu-2404-lts-amd64"
}

variable "ssh_user" {
  description = "Username for SSH access."
  type        = string
  default     = "ubuntu"
}

variable "ssh_public_key" {
  description = "OpenSSH public key for instance administration and CI/CD."
  type        = string
  default     = ""
}

variable "labels" {
  description = "Labels to apply to GCP resources."
  type        = map(string)
  default = {
    application = "sbm"
    managed_by  = "terraform"
    environment = "production"
  }
}
